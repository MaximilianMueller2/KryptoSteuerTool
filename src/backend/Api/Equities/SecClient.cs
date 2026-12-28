using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using KryptoSteuer.Application.Equities;
using KryptoSteuer.Application.Secrets;

namespace KryptoSteuer.Api.Equities;

/// <summary>Die Kontaktangabe taugt nicht; die Meldung ist für die Oberfläche gedacht.</summary>
public sealed class SecContactException(string message) : Exception(message);

/// <summary>
/// Pflichtmeldungen bei der US-Börsenaufsicht (SEC), kostenlos und ohne Schlüssel. Die SEC verlangt in jeder Anfrage eine E-Mail-Adresse. Die trägt der Nutzer selbst ein; ohne sie
/// fragt die App dort nichts ab. Sie liegt verschlüsselt in der Datenbank und geht nur an die SEC. Höchstens fünf Anfragen je Sekunde, erlaubt sind zehn.
/// </summary>
public sealed partial class SecClient(IHttpClientFactory clients, IServiceScopeFactory scopes, ISecretProtector protector, TimeProvider clock, ILogger<SecClient> logger) : ISecSource
{
    public const string DataClient = "sec-data", FilesClient = "sec-files";
    private const string KeyName = "sec-contact", ListKey = "sec-list", ListUrl = "/files/company_tickers.json";
    private static readonly TimeSpan Gap = TimeSpan.FromMilliseconds(200), ListAge = TimeSpan.FromDays(7);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private DateTimeOffset _last, _listAt;
    private bool _loaded;
    private string? _contact, _error;
    private SecDirectory? _list;

    [GeneratedRegex(@"^[A-Za-z0-9._%+\-]{1,64}@[A-Za-z0-9\-]+(\.[A-Za-z0-9\-]+)+$")]
    private static partial Regex Mail { get; }

    public async Task<SecStatus> StatusAsync(CancellationToken cancellationToken)
    {
        await LoadContactAsync(cancellationToken);
        return new(_contact is not null, _error);
    }

    /// <summary>Prüft die Angabe mit der Firmenliste und speichert sie verschlüsselt.</summary>
    /// <exception cref="SecContactException">Keine E-Mail-Adresse oder von der SEC abgelehnt.</exception>
    public async Task SaveContactAsync(string? input, CancellationToken cancellationToken)
    {
        var contact = input?.Trim() ?? "";
        if (contact.Length > 200 || !Mail.IsMatch(contact)) throw new SecContactException("Bitte eine E-Mail-Adresse eintragen, die SEC verlangt sie von jedem Programm.");
        SecDirectory list;
        try
        {
            using var doc = await FetchAsync(FilesClient, ListUrl, contact, cancellationToken) ?? throw new HttpRequestException("leer");
            list = SecDirectory.Read(doc.RootElement);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException)
        {
            throw new SecContactException(ex is HttpRequestException { StatusCode: HttpStatusCode.Forbidden } ? "Die SEC hat die Anfrage mit dieser Adresse abgelehnt." : "Die SEC antwortet gerade nicht. Versuch es in ein paar Minuten noch einmal.");
        }

        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IServiceKeyStore>().SaveAsync(KeyName, protector.Protect(contact), clock.GetUtcNow(), cancellationToken);
        await scope.ServiceProvider.GetRequiredService<IEquityStore>().SaveAsync(ListKey, list.Write(), clock.GetUtcNow(), cancellationToken);
        (_contact, _loaded, _error, _list, _listAt) = (contact, true, null, list, clock.GetUtcNow());
    }

    public async Task DeleteContactAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IServiceKeyStore>().SaveAsync(KeyName, null, clock.GetUtcNow(), cancellationToken);
        (_contact, _loaded, _error) = (null, true, null);
    }

    public async Task<SecDirectory?> DirectoryAsync(CancellationToken cancellationToken)
    {
        await LoadContactAsync(cancellationToken);
        if (_contact is not { } contact) return null;
        if (_list is { } fresh && clock.GetUtcNow() - _listAt < ListAge) return fresh;
        await using var scope = scopes.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IEquityStore>();
        if (_list is null && await store.LoadAsync(ListKey, cancellationToken) is { } stored) (_list, _listAt) = (SecDirectory.Parse(stored.Json), stored.AtUtc);
        if (_list is null) await RenewAsync(contact, cancellationToken);
        else if (clock.GetUtcNow() - _listAt >= ListAge)
        {
            // Neue Firmen sind selten: Die alte Liste genügt, bis die neue im Hintergrund da ist. Scheitert das, folgt der nächste Versuch morgen.
            _listAt = clock.GetUtcNow() - ListAge + TimeSpan.FromDays(1);
            _ = RenewQuietlyAsync(contact);
        }

        return _list;
    }

    private async Task RenewAsync(string contact, CancellationToken cancellationToken)
    {
        using var doc = await FetchAsync(FilesClient, ListUrl, contact, cancellationToken) ?? throw new HttpRequestException("Die Firmenliste der SEC fehlt.");
        var list = SecDirectory.Read(doc.RootElement);
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IEquityStore>().SaveAsync(ListKey, list.Write(), clock.GetUtcNow(), cancellationToken);
        (_list, _listAt) = (list, clock.GetUtcNow());
    }

    private async Task RenewQuietlyAsync(string contact)
    {
        try
        {
            await RenewAsync(contact, CancellationToken.None);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException)
        {
            logger.LogWarning("Firmenliste der SEC nicht erneuert: {Message}", ex.Message);
        }
    }

    public async Task<CompanyNumbers?> NumbersAsync(int cik, CancellationToken cancellationToken)
    {
        await LoadContactAsync(cancellationToken);
        if (_contact is not { } contact) return null;
        using var doc = await FetchAsync(DataClient, $"/api/xbrl/companyfacts/CIK{cik:D10}.json", contact, cancellationToken);
        return doc is null ? null : SecFacts.Read(doc.RootElement);
    }

    public async Task<CompanyEvents?> EventsAsync(int cik, CompanyEvents? known, CancellationToken cancellationToken)
    {
        await LoadContactAsync(cancellationToken);
        if (_contact is not { } contact) return null;
        using var doc = await FetchAsync(DataClient, $"/submissions/CIK{cik:D10}.json", contact, cancellationToken);
        if (doc is null) return null;
        var filings = CompanyFilings.Read(doc.RootElement);
        var forms = CompanyFilings.FormsOf(filings, DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime));
        var trades = new Dictionary<string, IReadOnlyList<InsiderTrade>>();
        var skipped = 0;
        foreach (var form in forms)
        {
            if (known?.Trades.GetValueOrDefault(form.Accession) is { } read) trades[form.Accession] = read;
            else if (trades.Count >= CompanyFilings.MostForms) skipped++;
            else if (await TradesAsync(cik, form, contact, cancellationToken) is { } fresh) trades[form.Accession] = fresh;
            else skipped++;
        }

        return new(CompanyFilings.ResultsOf(filings), trades, skipped);
    }

    /// <summary>Holt die Meldung in Rohform; die Liste nennt die aufbereitete Fassung in einem Unterordner.</summary>
    private async Task<IReadOnlyList<InsiderTrade>?> TradesAsync(int cik, CompanyFiling form, string contact, CancellationToken cancellationToken)
    {
        var file = form.Document[(form.Document.LastIndexOf('/') + 1)..];
        try
        {
            return await SendAsync(FilesClient, $"/Archives/edgar/data/{cik}/{form.Accession.Replace("-", "", StringComparison.Ordinal)}/{Uri.EscapeDataString(file)}", contact, body => Task.FromResult(CompanyFilings.ReadForm(body, cik)), cancellationToken);
        }
        catch (Exception ex) when (ex is XmlException or FormatException or NullReferenceException or ArgumentOutOfRangeException)
        {
            logger.LogWarning("Meldung {Accession} nicht lesbar: {Message}", form.Accession, ex.Message);
            return null;
        }
    }

    /// <returns><c>null</c>, wenn es die Seite nicht gibt: Dann meldet das Unternehmen keine auswertbaren Zahlen.</returns>
    private Task<JsonDocument?> FetchAsync(string client, string url, string contact, CancellationToken cancellationToken) =>
        SendAsync(client, url, contact, body => JsonDocument.ParseAsync(body, cancellationToken: cancellationToken), cancellationToken);

    private async Task<T?> SendAsync<T>(string client, string url, string contact, Func<Stream, Task<T>> read, CancellationToken cancellationToken) where T : class
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_last + Gap - clock.GetUtcNow() is { Ticks: > 0 } wait) await Task.Delay(wait, clock, cancellationToken);
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.TryAddWithoutValidation("User-Agent", $"Private use {contact}");
            using var response = await clients.CreateClient(client).SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound) return null;
            _error = response.StatusCode == HttpStatusCode.Forbidden ? "Die SEC lehnt Anfragen gerade ab. Prüfe deine Kontaktangabe." : null;
            response.EnsureSuccessStatusCode();
            // Erst ganz lesen: Die Auswerter für XML lesen nicht nebenläufig.
            using var body = new MemoryStream(await response.Content.ReadAsByteArrayAsync(cancellationToken));
            return await read(body);
        }
        finally
        {
            _last = clock.GetUtcNow();
            _gate.Release();
        }
    }

    private async Task LoadContactAsync(CancellationToken cancellationToken)
    {
        if (_loaded) return;
        await using var scope = scopes.CreateAsyncScope();
        var encrypted = await scope.ServiceProvider.GetRequiredService<IServiceKeyStore>().EncryptedAsync(KeyName, cancellationToken);
        try
        {
            _contact = encrypted is null ? null : protector.Unprotect(encrypted);
        }
        catch (CryptographicException ex)
        {
            logger.LogWarning(ex, "Kontaktangabe für die SEC nicht lesbar");
            _error = "Deine Kontaktangabe für die SEC ist nicht mehr lesbar. Trage sie bitte neu ein.";
        }

        _loaded = true;
    }
}
