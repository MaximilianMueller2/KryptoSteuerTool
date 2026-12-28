using System.Globalization;
using System.Net;
using System.Text.Json;
using KryptoSteuer.Application.Charting;

namespace KryptoSteuer.Api.Charting;

/// <summary>
/// Kerzen der Terminkontrakte bei OKX (öffentlich, ohne Anmeldung): <c>GET /api/v5/market/history-candles</c>. Übertragen werden nur Kürzel und Zeitraum, und nur, solange eine Seite mit Chart offen ist.
/// </summary>
public sealed class OkxCandles(HttpClient http, TimeProvider clock) : IContractCandles
{
    private const int PageSize = 300, MaxPages = 60, Tries = 4, AtOnce = 4;

    /// <summary>Erlaubt sind 20 Abfragen in zwei Sekunden je Anschluss, deshalb gilt der Abstand für alle Abrufe zusammen.</summary>
    private static readonly TimeSpan Gap = TimeSpan.FromMilliseconds(125), Pause = TimeSpan.FromSeconds(2);
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public async Task<IReadOnlyList<Candle>> GetAsync(string contract, bool hourly, DateTimeOffset from, CancellationToken cancellationToken)
    {
        var step = hourly ? TimeSpan.FromHours(1) : TimeSpan.FromDays(1);
        var result = new SortedDictionary<DateTimeOffset, Candle>();
        var before = clock.GetUtcNow() + step;
        // Kontrakte laufen ohne Pause, deshalb steht vorher fest, wo die nächste Seite beginnt. Fehlt doch einmal eine Kerze, überlappen sich zwei Seiten.
        for (var page = 0; page < MaxPages && before > from; page += AtOnce)
        {
            var needed = Math.Clamp((int)Math.Ceiling((before - from) / step / PageSize), 1, AtOnce);
            var pages = await Task.WhenAll(Enumerable.Range(0, needed).Select(i => PageAsync(contract, hourly, before - step * PageSize * i, cancellationToken)));
            foreach (var candle in pages.SelectMany(p => p).Where(c => c.At >= from)) result[candle.At] = candle;
            if (pages.Any(p => p.Length < PageSize)) break;
            before -= step * PageSize * needed;
        }

        return [.. result.Values];
    }

    private async Task<Candle[]> PageAsync(string contract, bool hourly, DateTimeOffset before, CancellationToken cancellationToken)
    {
        using var doc = JsonDocument.Parse(await ReadAsync($"/api/v5/market/history-candles?instId={Uri.EscapeDataString(contract)}-USDT-SWAP&bar={(hourly ? "1H" : "1Dutc")}&limit={PageSize}&after={before.ToUnixTimeMilliseconds()}", cancellationToken));
        // OKX meldet Fehler auch mit Status 200.
        if (doc.RootElement.GetProperty("code").GetString() is not "0" and var code) throw new HttpRequestException($"OKX meldet Fehler {code}.");
        return [.. doc.RootElement.GetProperty("data").EnumerateArray().Select(Read)];
    }

    private async Task<string> ReadAsync(string url, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            await Gate.WaitAsync(cancellationToken);
            // Der Nächste darf nach dem Abstand starten, auch wenn diese Antwort noch aussteht.
            _ = Task.Delay(Gap, CancellationToken.None).ContinueWith(_ => Gate.Release(), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
            using var response = await http.GetAsync(url, cancellationToken);
            if (response.StatusCode != HttpStatusCode.TooManyRequests || attempt == Tries) return await response.EnsureSuccessStatusCode().Content.ReadAsStringAsync(cancellationToken);
            await Task.Delay(Pause * attempt, cancellationToken);
        }
    }

    /// <summary>Beginn, Eröffnung, Hoch, Tief, Schluss, Umsatz in Kontrakten, Umsatz in Stück; neueste zuerst.</summary>
    private static Candle Read(JsonElement row)
    {
        double D(int i) => double.Parse(row[i].GetString()!, NumberStyles.Float, CultureInfo.InvariantCulture);
        return new(DateTimeOffset.FromUnixTimeMilliseconds(long.Parse(row[0].GetString()!, CultureInfo.InvariantCulture)), D(1), D(2), D(3), D(4), D(6));
    }
}
