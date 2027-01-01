using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using KryptoSteuer.Api.Bitcoin;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Licensing;
using KryptoSteuer.Application.Secrets;

namespace KryptoSteuer.Api.Market;

/// <param name="Rejected">FRED hat den gespeicherten Schlüssel zuletzt abgelehnt.</param>
/// <param name="RetryAtUtc">Ohne Schlüssel: So lange fragt die App nach einer Sperre nicht mehr.</param>
public sealed record FredStatus(bool HasKey, bool Rejected, DateTimeOffset? RetryAtUtc);

/// <summary>Der Schlüssel taugt nicht; die Meldung ist für die Oberfläche gedacht.</summary>
public sealed class FredKeyException(string message) : Exception(message);

/// <summary>
/// Zugang zur Datenbank FRED für alle Reihen. Mit eigenem, kostenlosem Schlüssel über die offizielle Schnittstelle. Ohne Schlüssel über den CSV-Abruf der Website: Dort lässt FRED
/// Programme nach wenigen Anfragen ohne Antwort hängen. Deshalb läuft immer nur eine Anfrage, und nach einer Störung ist eine Stunde Pause.
/// </summary>
public sealed partial class FredClient(IHttpClientFactory clients, IServiceScopeFactory scopes, ISecretProtector protector, TimeProvider clock, LicencePolicy licences, ILogger<FredClient> logger)
{
    public const string Provider = "FRED, Federal Reserve Bank of St. Louis";
    public const string CsvClient = "fred", ApiClient = "fred-api";
    private const string KeyName = "fred";

    private static readonly TimeSpan Pause = TimeSpan.FromHours(1);
    /// <summary>Mindestabstand laut robots.txt der Website.</summary>
    private static readonly TimeSpan Gap = TimeSpan.FromSeconds(1);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private DateTimeOffset _last, _pausedUntil;
    private bool _keyLoaded, _rejected;
    private string? _key;

    [GeneratedRegex("^[a-z0-9]{32}$")]
    private static partial Regex KeyPattern { get; }

    public async Task<FredStatus> StatusAsync(CancellationToken cancellationToken)
    {
        // Nur beim ersten Mal warten: Ein hängender Abruf soll die Anzeige nicht aufhalten.
        if (!_keyLoaded)
        {
            await _gate.WaitAsync(cancellationToken);
            try
            {
                await KeyAsync(cancellationToken);
            }
            finally
            {
                _gate.Release();
            }
        }

        var hasKey = _key is not null || _rejected;
        return new(hasKey, _rejected, !hasKey && _pausedUntil > clock.GetUtcNow() ? _pausedUntil : null);
    }

    /// <summary>Prüft den Schlüssel mit einer kleinen Anfrage und speichert ihn verschlüsselt.</summary>
    /// <exception cref="FredKeyException">Kein Schlüssel von FRED oder dort unbekannt.</exception>
    public async Task SaveKeyAsync(string? input, CancellationToken cancellationToken)
    {
        var key = input?.Trim() ?? "";
        if (!KeyPattern.IsMatch(key)) throw new FredKeyException("Ein Schlüssel von FRED hat 32 Zeichen, nur Kleinbuchstaben und Ziffern.");
        await _gate.WaitAsync(cancellationToken);
        try
        {
            try
            {
                await ApiAsync(key, "DFEDTARU", DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).AddDays(-7), false, cancellationToken);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException)
            {
                throw new FredKeyException("FRED antwortet gerade nicht. Versuch es in ein paar Minuten noch einmal.");
            }

            await StoreAsync(protector.Protect(key), cancellationToken);
            (_key, _keyLoaded, _rejected) = (key, true, false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task DeleteKeyAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await StoreAsync(null, cancellationToken);
            (_key, _keyLoaded, _rejected) = (null, true, false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <param name="from">Erster Tag; <c>null</c> lädt alles.</param>
    /// <param name="monthEnd">Letzter Wert je Monat statt Tageswerte.</param>
    public async Task<IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> GetAsync(IReadOnlyList<string> codes, DateOnly? from, bool monthEnd, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var key = await KeyAsync(cancellationToken);
            if (_rejected) throw new HttpRequestException("FRED hat den gespeicherten Schlüssel abgelehnt.");
            if (key is null) return await CsvAsync(codes, from, monthEnd, cancellationToken);

            var result = new Dictionary<string, IReadOnlyList<SeriesPoint>>();
            foreach (var code in codes)
                try
                {
                    // Fremde Rechte an einer Reihe: Sie fehlt dann, die übrigen kommen trotzdem.
                    result[code] = !licences.AllowsFred(code) ? [] : await ApiAsync(key, code, from, monthEnd, cancellationToken);
                }
                catch (FredKeyException ex)
                {
                    _rejected = true;
                    throw new HttpRequestException(ex.Message);
                }

            return result;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Höchstens eine Anfrage je Sekunde, mit und ohne Schlüssel.</summary>
    private async Task WaitAsync(CancellationToken cancellationToken)
    {
        if (_last + Gap - clock.GetUtcNow() is { Ticks: > 0 } wait) await Task.Delay(wait, clock, cancellationToken);
    }

    private async Task<IReadOnlyList<SeriesPoint>> ApiAsync(string key, string code, DateOnly? from, bool monthEnd, CancellationToken cancellationToken)
    {
        var url = $"/fred/series/observations?series_id={code}&api_key={key}&file_type=json" + (from is { } d ? $"&observation_start={BitcoinJson.Day(d)}" : "") + (monthEnd ? "&frequency=m&aggregation_method=eop" : "");
        await WaitAsync(cancellationToken);
        using var response = await clients.CreateClient(ApiClient).GetAsync(url, cancellationToken);
        _last = clock.GetUtcNow();
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Forbidden && (await response.Content.ReadAsStringAsync(cancellationToken)).Contains("api_key", StringComparison.Ordinal))
            throw new FredKeyException("FRED kennt diesen Schlüssel nicht. Kopiere ihn noch einmal vollständig.");
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        // Ein Punkt steht für „kein Wert an diesem Tag“.
        return [.. doc.RootElement.GetProperty("observations").EnumerateArray().Where(o => o.GetProperty("value").GetString() is not ("." or "" or null))
            .Select(o => new SeriesPoint(DateOnly.ParseExact(o.GetProperty("date").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture), BitcoinJson.Number(o.GetProperty("value"))))];
    }

    /// <summary>Mehrere Reihen in einer Anfrage; bei gemischten Rhythmen kommt ein ZIP mit einer CSV je Rhythmus.</summary>
    private async Task<IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> CsvAsync(IReadOnlyList<string> codes, DateOnly? from, bool monthEnd, CancellationToken cancellationToken)
    {
        if (clock.GetUtcNow() < _pausedUntil) throw new HttpRequestException("FRED hat zuletzt nicht geantwortet, die App wartet mit der nächsten Anfrage.");
        await WaitAsync(cancellationToken);
        var url = $"/graph/fredgraph.csv?id={string.Join(',', codes)}" + (from is { } d ? $"&cosd={string.Join(',', codes.Select(_ => BitcoinJson.Day(d)))}" : "") + (monthEnd ? "&fq=Monthly&fam=eop" : "");
        byte[] bytes;
        try
        {
            bytes = await clients.CreateClient(CsvClient).GetByteArrayAsync(url, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException)
        {
            _pausedUntil = clock.GetUtcNow() + Pause;
            throw;
        }
        finally
        {
            _last = clock.GetUtcNow();
        }

        var result = new Dictionary<string, IReadOnlyList<SeriesPoint>>();
        foreach (var file in Files(bytes))
            foreach (var code in file.Split('\n')[0].Trim().Split(',').Skip(1).Intersect(codes)) result[code] = FredCsv.Parse(file, code);
        return result.Count == codes.Count ? result : throw new FormatException("In der Antwort von FRED fehlen Reihen.");
    }

    private static IEnumerable<string> Files(byte[] bytes)
    {
        if (bytes is not [(byte)'P', (byte)'K', ..])
        {
            yield return Encoding.UTF8.GetString(bytes);
            yield break;
        }

        using var zip = new ZipArchive(new MemoryStream(bytes));
        foreach (var entry in zip.Entries.Where(e => e.Name.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)))
        {
            using var reader = new StreamReader(entry.Open());
            yield return reader.ReadToEnd();
        }
    }

    private async Task<string?> KeyAsync(CancellationToken cancellationToken)
    {
        if (_keyLoaded) return _key;
        await using var scope = scopes.CreateAsyncScope();
        var encrypted = await scope.ServiceProvider.GetRequiredService<IServiceKeyStore>().EncryptedAsync(KeyName, cancellationToken);
        try
        {
            _key = encrypted is null ? null : protector.Unprotect(encrypted);
        }
        catch (CryptographicException ex)
        {
            logger.LogWarning(ex, "Schlüssel für FRED nicht lesbar");
            _rejected = true;
        }

        _keyLoaded = true;
        return _key;
    }

    private async Task StoreAsync(string? encrypted, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IServiceKeyStore>().SaveAsync(KeyName, encrypted, clock.GetUtcNow(), cancellationToken);
    }
}
