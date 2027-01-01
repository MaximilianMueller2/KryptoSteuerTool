using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KryptoSteuer.Application.Banking;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Application.Secrets;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Importers.Banking;

/// <param name="Waiting">Der Schlüssel ist gespeichert, die Anmeldung bei der Bank steht noch aus.</param>
/// <param name="ValidUntil">Bis dahin gilt die Freigabe; danach meldet man sich neu an.</param>
/// <param name="NewerCount">Bewegungen auf dem Konto, die jünger sind als die letzte Buchung in der App.</param>
/// <param name="NewestOn">Tag der jüngsten davon.</param>
public sealed record BankStatus(bool Configured, bool Waiting, DateTimeOffset? ValidUntil, DateTimeOffset? LastSyncAtUtc, string? Error, int NewerCount, DateOnly? NewestOn)
{
    /// <summary>Name der Bank, bei der die Freigabe gilt.</summary>
    public string? Bank { get; init; }
    /// <summary>Ein Schlüssel für Enable Banking liegt schon vor, von diesem oder einem anderen Konto; er gilt für alle Banken.</summary>
    public bool KeyKnown { get; init; }
    /// <summary>Vorher fragt die App die Bank nicht; <c>null</c>, wenn der nächste Abruf schon fällig ist.</summary>
    public DateTimeOffset? NextFetchAtUtc { get; init; }
    /// <summary>Die letzte Anmeldung gelang, brachte aber kein Konto: Es fehlt die Freigabe bei Enable Banking.</summary>
    public bool Unlinked { get; init; }
    /// <summary>Der Browser kommt über die App selbst zurück und warnt beim ersten Mal vor deren Zertifikat.</summary>
    public bool OwnReturn { get; init; }
}

/// <param name="Url">Anmeldeseite der Bank; fehlt sie, ist die Bank noch nicht eindeutig.</param>
/// <param name="Banks">Banken zur Auswahl.</param>
public sealed record BankStart(string? Url, IReadOnlyList<string> Banks)
{
    /// <summary>Nach der Anmeldung führt der Browser von selbst in die App zurück; sonst muss der Nutzer die Adresse einfügen.</summary>
    public bool Returns { get; init; }
}

/// <param name="Own">Die App bedient <c>https://localhost/zurueck</c> selbst (Dienst „zurueck“ in docker-compose.yml).</param>
public sealed record BankReturnPage(bool Own);

public enum BankOutcome { Connected, Unlinked, Cancelled, Failed }

/// <summary>Womit die Rückkehr von der Bank endete und zu welchem Konto sie gehört.</summary>
public sealed record BankReturn(Guid AccountId, string Bank, BankOutcome Outcome, string? Message);

/// <summary>Die Anmeldung gelang, aber das Konto ist bei Enable Banking nicht für die Anwendung freigegeben.</summary>
public sealed class BankUnlinkedException(string message) : ExchangeSyncException(message);

public sealed class BankCancelledException(string message) : ExchangeSyncException(message);

/// <summary>
/// Bankkonten und Trade Republic über die gesetzliche Kontoschnittstelle (PSD2). Den Zugang vermittelt Enable Banking, die Anmeldung geschieht auf der Seite der Bank; die App sieht
/// weder Zugangsdaten noch PIN. Geliefert werden Guthaben und Umsätze, aber kein Depot. Umsätze liegen in einer eigenen Tabelle (<see cref="BankMovement"/>) und werden nie zu Buchungen der Steuer:
/// Bei Trade Republic kommen diese weiter aus dem Export, und die App sagt, wenn er veraltet ist.
/// </summary>
public sealed class BankSyncService(IExchangeSyncStore store, IImportStore importStore, ISecretProtector secrets, IServiceKeyStore keys, IBankClientFactory clients, IBankMoveStore moves, IBankFetchStore fetches, BankReturnPage page, TimeProvider clock) : IExchangeConnector
{
    public const string ProviderKey = "bank";
    /// <summary>Ein noch nicht bestätigter Zugang liegt getrennt, damit eine laufende Verbindung beim Erneuern weiter gilt.</summary>
    private const string SetupKey = "bank-setup";
    /// <summary>Der Schlüssel gehört zur Anwendung bei Enable Banking und gilt für alle Banken; er überlebt Abbruch und Trennen, damit ihn niemand zweimal heraussuchen muss.</summary>
    public const string SharedKey = "enable-banking";
    /// <summary>Steht im gespeicherten Zugang statt der Kennung der Anmeldung, wenn bei Enable Banking die Freigabe fehlte.</summary>
    private const string UnlinkedMark = "unlinked";
    private const string TradeRepublic = "Trade Republic", Country = "DE";
    /// <param name="OverlapDays">So weit zurück fragt jeder Abruf erneut, weil Banken Umsätze nachtragen.</param>
    private const int MaxPages = 100, HistoryDays = 90, OverlapDays = 14;

    /// <summary>Banken buchen einen Handel oft erst Tage später; so lange gilt eine Bewegung noch als die schon bekannte Buchung.</summary>
    internal const int BookingDelayDays = 3;

    /// <summary>Kurz nach einem gelungenen Abruf bringt ein zweiter Anstoß nichts Neues und kostete nur einen der wenigen Abrufe.</summary>
    private static readonly TimeSpan Fresh = TimeSpan.FromMinutes(1);

    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    /// <summary>Kurz vor Ablauf bleibt Reserve, weil Banken die Höchstdauer verschieden runden.</summary>
    private static readonly TimeSpan Reserve = TimeSpan.FromHours(1);

    /// <summary>Gebuchtes Guthaben zuerst, dann verfügbares.</summary>
    private static readonly string[] BalanceTypes = ["ITBD", "CLBD", "XPCD", "ITAV", "CLAV"];

    /// <param name="Hash">Kennung des Kontos, die auch nach einer neuen Freigabe gleich bleibt.</param>
    private sealed record Detail(string? Hash, string? Iban, string? Type)
    {
        public string? Identity => Hash ?? Iban;
        /// <summary>Ein Kredit ist kein Guthaben; er gehört als Schuld ins Vermögen und wird dort eingetragen.</summary>
        public bool IsLoan => Type == "LOAN";
    }

    /// <param name="Bank">Fehlt bei Verbindungen, die es schon gab, als nur Trade Republic möglich war.</param>
    private sealed record Access(string Session, DateTimeOffset ValidUntil, string[] Accounts, Dictionary<string, decimal> Balances, DateTimeOffset? BalancesAtUtc, string? Bank = null, Dictionary<string, Detail>? Details = null)
    {
        public string BankName => Bank ?? TradeRepublic;

        /// <summary>Wofür ein Abruf zählt: für die Verbindung und für jedes echte Bankkonto darin.</summary>
        public string[] FetchKeys(Guid accountId) => [BankFetchLimit.OfConnection(accountId), .. Accounts.Select(DetailOf).Where(d => d is { IsLoan: false, Identity: not null }).Select(d => BankFetchLimit.OfBankAccount(d!.Identity!)).Distinct()];

        public Detail? DetailOf(string uid) => Details?.GetValueOrDefault(uid);
    }

    public string Provider => ProviderKey;
    public string DisplayName => "Die Bank";

    public ConnectorTraits Traits { get; } = ConnectorTraits.StandingOnly(BankFetchLimit.Pause, onlyCash: true);

    public async Task<DateTimeOffset?> RestsUntilAsync(Guid accountId, CancellationToken cancellationToken) =>
        await store.GetCredentialAsync(accountId, ProviderKey, cancellationToken) is { } c ? await NextAsync(accountId, AccessOf(c), cancellationToken) : null;

    /// <summary>Es zählt immer das Konto, das am längsten warten muss.</summary>
    private async Task<DateTimeOffset?> NextAsync(Guid accountId, Access access, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        return (await fetches.TakenAsync(access.FetchKeys(accountId), now, cancellationToken)).Values.Max(t => BankFetchLimit.NextAt(t, now));
    }

    /// <summary>
    /// Prüft den Schlüssel und nennt die Adresse, auf der man sich bei der Bank anmeldet. Ohne neuen Schlüssel gilt der gespeicherte, auch der eines anderen Kontos.
    /// Passt <paramref name="bank"/> auf mehrere Banken (etwa „Sparkasse“), kommt stattdessen die Auswahl; geraten wird nie.
    /// </summary>
    public async Task<BankStart> StartAsync(Guid accountId, BankKey? key, string bank, CancellationToken cancellationToken)
    {
        if (!await importStore.AccountExistsAsync(accountId, cancellationToken)) throw new ExchangeSyncException("Das Konto existiert nicht.");
        key ??= await KnownKeyAsync(accountId, cancellationToken) ?? throw new ExchangeSyncException("Bitte zuerst die Schlüsseldatei von Enable Banking auswählen.");
        key = new(key.ApplicationId.Trim(), key.PrivateKey.Trim());
        if (!Guid.TryParse(key.ApplicationId, out _)) throw new ExchangeSyncException("Die Kennung der Anwendung sieht nicht richtig aus. Sie ist der Dateiname der Schlüsseldatei ohne „.pem“.");

        return await FriendlyAsync(async () =>
        {
            var client = clients.Create(key);
            var app = await client.GetAsync("/application", cancellationToken);
            if (!string.Equals(BankJson.Text(app, "environment"), "PRODUCTION", StringComparison.OrdinalIgnoreCase))
                throw new ExchangeSyncException("Das ist eine Test-Anwendung („Sandbox“) ohne echte Banken. Lege bei Enable Banking eine mit „Production“ an.");
            if (app.TryGetProperty("active", out var active) && active.ValueKind == JsonValueKind.False)
                throw new ExchangeSyncException("Deine Anwendung ist noch nicht freigeschaltet. Klicke bei Enable Banking auf „Activate by linking accounts“ und wähle deine Bank.");
            var (redirect, returns) = ReturnOf(BankJson.List(app, "redirect_urls").Select(u => u.GetString()).OfType<string>().Where(u => !string.IsNullOrWhiteSpace(u)).ToList());
            await ShareKeyAsync(key, cancellationToken);

            var offered = BankJson.List(await client.GetAsync($"/aspsps?country={Country}&psu_type=personal", cancellationToken), "aspsps").Where(b => BankJson.Text(b, "name") is not null).ToList();
            var found = Matching(offered, bank);
            if (found.Count == 0 && Simple(bank) == Simple(TradeRepublic)) throw new ExchangeSyncException("Enable Banking bietet Trade Republic gerade nicht an. Bitte später erneut versuchen.");
            if (found.Count != 1) return new BankStart(null, (found.Count == 0 ? offered : found).Select(b => BankJson.Text(b, "name")!).Distinct().Order(StringComparer.OrdinalIgnoreCase).ToList());
            var (chosen, name) = (found[0], BankJson.Text(found[0], "name")!);
            var allowed = long.TryParse(BankJson.Text(chosen, "maximum_consent_validity"), out var seconds) && seconds > Reserve.TotalSeconds * 2 ? TimeSpan.FromSeconds(seconds) : TimeSpan.FromDays(HistoryDays);
            var state = Guid.NewGuid().ToString();
            var started = await client.PostAsync("/auth", new
            {
                access = new { valid_until = (clock.GetUtcNow() + allowed - Reserve).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture) },
                aspsp = new { name, country = Country },
                state, redirect_url = redirect, psu_type = "personal", language = "de",
            }, cancellationToken);
            var url = BankJson.Text(started, "url");
            // Die Adresse öffnet der Browser; nur eine echte Webadresse darf dort landen.
            if (!Uri.TryCreate(url, UriKind.Absolute, out var address) || address.Scheme != Uri.UriSchemeHttps) throw new ExchangeSyncException("Enable Banking hat keine Anmeldeseite genannt.");

            await SaveAsync(accountId, SetupKey, key, $"{state}|{name}", cancellationToken);
            return new BankStart(url, []) { Returns = returns };
        });
    }

    /// <summary>
    /// Wählt die Adresse, die zur App zurückführt: zuerst eine Weiterleitung auf eigener Adresse („…/zurueck“), dann <c>https://localhost/zurueck</c>.
    /// Enable Banking nimmt nur https-Adressen an, die App selbst läuft ohne.
    /// </summary>
    private (string Url, bool Returns) ReturnOf(List<string> urls)
    {
        if (urls.Count == 0) throw new ExchangeSyncException("Deiner Anwendung fehlt die Rücksprung-Adresse.");
        static Uri? Parse(string url) => Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps ? u : null;
        static bool IsReturn(Uri u) => u.AbsolutePath.TrimEnd('/').Split('/')[^1] is "zurueck" or "zurueck.html";
        if (urls.Find(u => Parse(u) is { IsLoopback: false } a && IsReturn(a)) is { } forwarded) return (forwarded, true);
        var local = urls.Find(u => Parse(u) is { Host: "localhost", IsDefaultPort: true } a && IsReturn(a));
        return (local ?? urls[0], local is not null && page.Own);
    }

    /// <summary>Der Browser kommt von der Bank zurück: Die Kennung der Anmeldung sagt, zu welchem Konto sie gehört, auch wenn mehrere warten.</summary>
    public async Task<BankReturn> ReturnAsync(string address, CancellationToken cancellationToken)
    {
        if (ParametersOf(address).GetValueOrDefault("state") is { Length: > 0 } state && state != UnlinkedMark)
            foreach (var id in await store.AccountsWithCredentialsAsync(SetupKey, cancellationToken))
            {
                if (await store.GetCredentialAsync(id, SetupKey, cancellationToken) is not { } setup) continue;
                var (waiting, bank) = PendingOf(setup);
                if (waiting != state) continue;
                try
                {
                    await ConfirmAsync(id, address, cancellationToken);
                    return new(id, bank, BankOutcome.Connected, null);
                }
                catch (ExchangeSyncException ex)
                {
                    return new(id, bank, ex switch { BankUnlinkedException => BankOutcome.Unlinked, BankCancelledException => BankOutcome.Cancelled, _ => BankOutcome.Failed }, ex.Message);
                }
            }
        throw new ExchangeSyncException("Diese Anmeldung ist schon abgeschlossen oder abgelaufen. Starte sie beim Konto einfach neu.");
    }

    private (string State, string Bank) PendingOf(ExchangeCredential setup)
    {
        var parts = secrets.Unprotect(setup.EncryptedPassphrase).Split('|', 2);
        return (parts[0], parts.Length > 1 ? parts[1] : TradeRepublic);
    }

    /// <summary>Schließt die Anmeldung ab: <paramref name="address"/> ist die Adresse, auf der der Browser nach der Bestätigung gelandet ist.</summary>
    public async Task ConfirmAsync(Guid accountId, string address, CancellationToken cancellationToken)
    {
        var setup = await store.GetCredentialAsync(accountId, SetupKey, cancellationToken) ?? throw new ExchangeSyncException("Bitte zuerst die Anmeldung starten.");
        var answer = ParametersOf(address);
        var (expected, bank) = PendingOf(setup);
        if (answer.ContainsKey("error"))
        {
            // Die Anmeldung ist damit verbraucht; die nächste bekommt eine neue Kennung.
            if (answer.GetValueOrDefault("state") == expected) await DropSetupAsync(accountId, setup, cancellationToken);
            throw new BankCancelledException("Die Freigabe wurde abgebrochen. Du kannst die Anmeldung jederzeit neu starten.");
        }

        if (!answer.TryGetValue("code", out var code) || code.Length == 0)
            throw new ExchangeSyncException("In der Adresse fehlt die Bestätigung. Kopiere die ganze Adresse aus der Adresszeile, sie enthält „code=“.");
        if (expected == UnlinkedMark || answer.GetValueOrDefault("state") != expected) throw new ExchangeSyncException("Diese Adresse gehört zu einer anderen Anmeldung. Bitte noch einmal starten.");

        var key = KeyOf(setup);
        var session = await FriendlyAsync(() => clients.Create(key).PostAsync("/sessions", new { code }, cancellationToken));
        var accounts = BankJson.List(session, "accounts").ToList();
        var uids = accounts.Select(a => BankJson.Text(a, "uid")).OfType<string>().ToArray();
        // Für den privaten Zugang streicht der Dienst jedes Konto, das dort nicht mit der Anwendung verknüpft ist, und meldet das nicht als Fehler. An der Anmeldung bei der Bank liegt es dann nicht.
        if (accounts.Count == 0)
        {
            await SaveAsync(accountId, SetupKey, key, $"{UnlinkedMark}|{bank}", cancellationToken);
            throw new BankUnlinkedException($"Deine Anmeldung hat geklappt. Es fehlt noch die einmalige Freigabe für {bank} bei Enable Banking: Dort auf „Link accounts“ klicken und {bank} wählen. Die Anmeldung aus der App heraus ersetzt das nicht.");
        }

        if (uids.Length == 0)
        {
            await DropSetupAsync(accountId, setup, cancellationToken);
            throw new ExchangeSyncException($"{bank} gibt für dieses Konto weder Guthaben noch Umsätze heraus. Verbinden lässt es sich deshalb nicht.");
        }

        var until = session.TryGetProperty("access", out var access) && DateTimeOffset.TryParse(BankJson.Text(access, "valid_until"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at)
            ? at.ToUniversalTime() : clock.GetUtcNow().AddDays(HistoryDays);

        var saved = new Access(BankJson.Text(session, "session_id") ?? "", until, uids, [], null, bank,
            accounts.Where(a => BankJson.Text(a, "uid") is not null).ToDictionary(a => BankJson.Text(a, "uid")!, a => new Detail(BankJson.Text(a, "identification_hash"), IbanOf(a), BankJson.Text(a, "cash_account_type"))));
        // Nach dem Erneuern gilt der bisherige Stand weiter: Bis zum nächsten erlaubten Abruf fehlte er sonst.
        if (await store.GetCredentialAsync(accountId, ProviderKey, cancellationToken) is { } earlier && AccessOf(earlier) is var before && before.Details is not null
            && before.FetchKeys(accountId).Order().SequenceEqual(saved.FetchKeys(accountId).Order()))
            saved = saved with { Balances = before.Balances, BalancesAtUtc = before.BalancesAtUtc };
        await SaveAsync(accountId, ProviderKey, key, JsonSerializer.Serialize(saved), cancellationToken);
        await DropSetupAsync(accountId, setup, cancellationToken);
        if (accounts.Select(IbanOf).FirstOrDefault(i => i is not null) is { } iban)
            await store.SetAccountIdentifierIfEmptyAsync(accountId, $"IBAN {iban}", cancellationToken);
    }

    public async Task<BankStatus> StatusAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var pending = await store.GetCredentialAsync(accountId, SetupKey, cancellationToken) is { } setup ? PendingOf(setup) : default;
        var (waiting, unlinked) = (pending.State is not null and not UnlinkedMark, pending.State == UnlinkedMark);
        if (await store.GetCredentialAsync(accountId, ProviderKey, cancellationToken) is not { } credential)
            return new(false, waiting, null, null, null, 0, null) { KeyKnown = await KnownKeyAsync(accountId, cancellationToken) is not null, Unlinked = unlinked, OwnReturn = page.Own, Bank = pending.Bank };
        var access = AccessOf(credential);
        // Ohne eine einzige Buchung fehlt der ganze Export; das sagt schon das Konto selbst.
        var last = await store.LastBookingAsync(accountId, cancellationToken);
        var newer = last is { } l ? (await moves.AmountsAsync(accountId, NewSince(l), cancellationToken)).Select(m => m.Day).ToArray() : [];
        return new(true, waiting, access.ValidUntil, credential.LastSyncAtUtc, SyncSummary.ErrorOf(credential.LastSyncSummary), newer.Length, newer.Length == 0 ? null : newer.Max()) { Bank = access.BankName, KeyKnown = true, Unlinked = unlinked, OwnReturn = page.Own, NextFetchAtUtc = await NextAsync(accountId, access, cancellationToken) };
    }

    /// <summary>Ab diesem Tag gilt eine Bewegung als neuer als die letzte Buchung der App.</summary>
    public static DateOnly NewSince(DateTimeOffset lastBooking) => DateOnly.FromDateTime(lastBooking.UtcDateTime).AddDays(BookingDelayDays + 1);

    /// <summary>Entfernt die Freigabe; der gemeinsame Schlüssel bleibt, bis der Nutzer unter „Deine Daten“ alle Zugänge widerruft. Die Freigabe wird auch bei der Bank beendet, soweit sie erreichbar ist.</summary>
    public async Task<bool> RemoveAsync(Guid accountId, CancellationToken cancellationToken)
    {
        if (await store.GetCredentialAsync(accountId, ProviderKey, cancellationToken) is { } credential)
        {
            await KeepKeyAsync(credential, cancellationToken);
            try
            {
                await clients.Create(KeyOf(credential)).DeleteAsync($"/sessions/{Uri.EscapeDataString(AccessOf(credential).Session)}", cancellationToken);
            }
            catch (Exception ex) when (ex is BankApiException or HttpRequestException or CryptographicException)
            {
                // Ohne den Schlüssel, den die App gleich löscht, nützt die Freigabe niemandem mehr; sie endet spätestens von selbst.
            }
        }

        var setup = await store.GetCredentialAsync(accountId, SetupKey, cancellationToken);
        if (setup is not null) await DropSetupAsync(accountId, setup, cancellationToken);
        return await store.DeleteCredentialAsync(accountId, ProviderKey, cancellationToken) || setup is not null;
    }

    /// <summary>Bricht nur die offene Anmeldung ab; eine bestehende Verbindung bleibt.</summary>
    public async Task CancelAsync(Guid accountId, CancellationToken cancellationToken)
    {
        if (await store.GetCredentialAsync(accountId, SetupKey, cancellationToken) is { } setup) await DropSetupAsync(accountId, setup, cancellationToken);
    }

    private async Task DropSetupAsync(Guid accountId, ExchangeCredential setup, CancellationToken cancellationToken)
    {
        await KeepKeyAsync(setup, cancellationToken);
        await store.DeleteCredentialAsync(accountId, SetupKey, cancellationToken);
    }

    /// <summary>Bei Verbindungen von früher lag der Schlüssel nur beim Konto.</summary>
    private async Task KeepKeyAsync(ExchangeCredential credential, CancellationToken cancellationToken)
    {
        if (await keys.EncryptedAsync(SharedKey, cancellationToken) is not null) return;
        try
        {
            await ShareKeyAsync(KeyOf(credential), cancellationToken);
        }
        catch (CryptographicException)
        {
            // Nicht mehr lesbar, dann hülfe er auch später nicht.
        }
    }

    private Task ShareKeyAsync(BankKey key, CancellationToken cancellationToken) =>
        keys.SaveAsync(SharedKey, secrets.Protect(JsonSerializer.Serialize(key)), clock.GetUtcNow(), cancellationToken);

    public async Task<ExchangeSyncResult> SyncAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var credential = await RequireAsync(accountId, cancellationToken);
        var (now, access) = (clock.GetUtcNow(), AccessOf(credential));
        if (access.BalancesAtUtc is { } fetched && now - fetched < Fresh && credential.LastSyncAtUtc is not null && SyncSummary.ErrorOf(credential.LastSyncSummary) is null) return Nothing();
        var keys = access.FetchKeys(accountId);
        var expired = now >= access.ValidUntil;
        // Gezählt wird vor der ersten Anfrage und in jedem Fall: Auch ein Fehlversuch ist für die Bank ein Abruf.
        if (!expired && !await fetches.TryTakeAsync(keys, now, sameFetch: false, cancellationToken)) throw new ExchangeSyncException(TooEarly(await NextAsync(accountId, access, cancellationToken)));
        credential.LastSyncAtUtc = now;
        await store.SaveCredentialAsync(credential, cancellationToken);
        try
        {
            if (expired) throw new BankApiException("EXPIRED_SESSION", "Die Freigabe ist abgelaufen. Bitte die Verbindung erneuern.");
            var client = clients.Create(KeyOf(credential));
            var (balances, entries) = (new Dictionary<string, decimal>(), new List<BankMoveEntry>());
            var oldest = DateOnly.FromDateTime(now.UtcDateTime).AddDays(-HistoryDays + 1);
            var last = await moves.LastDayAsync(accountId, cancellationToken);
            // Kurz nach der Anmeldung geben viele Banken mehr als 90 Tage heraus. Bei Trade Republic zählt nur, was nach dem letzten Export kam.
            // Später nicht mehr: Lehnt die Bank das ab, kostet der zweite Versuch einen weiteren Abruf.
            var whole = last is null && access.BalancesAtUtc is null && Simple(access.BankName) != Simple(TradeRepublic);
            var from = last is { } l && l.AddDays(-OverlapDays) > oldest ? l.AddDays(-OverlapDays) : oldest;
            foreach (var uid in access.Accounts)
            {
                var detail = access.DetailOf(uid);
                if (detail is { IsLoan: true }) continue;
                foreach (var (currency, amount) in BalanceOf(await client.GetAsync($"/accounts/{Uri.EscapeDataString(uid)}/balances", cancellationToken), access.BankName))
                    balances[currency] = balances.GetValueOrDefault(currency) + amount;
                entries.AddRange(await MovesAsync(client, accountId, uid, detail, whole, from, cancellationToken));
            }

            await moves.AddAsync(accountId, entries, cancellationToken);
            credential.EncryptedPassphrase = secrets.Protect(JsonSerializer.Serialize(access with { Balances = balances, BalancesAtUtc = now }));
            var result = Nothing();
            credential.LastSyncSummary = SyncSummary.Succeeded(result);
            await store.SaveCredentialAsync(credential, cancellationToken);
            return result;
        }
        catch (Exception ex) when (ex is BankApiException or FormatException)
        {
            if (ex is BankApiException { LimitReached: true }) await fetches.ExhaustAsync(keys, now, cancellationToken);
            credential.LastSyncSummary = SyncSummary.Failed(ex.Message);
            await store.SaveCredentialAsync(credential, cancellationToken);
            throw new ExchangeSyncException(ex.Message);
        }
    }

    private static ExchangeSyncResult Nothing() => new(new ImportReport(0, 0, 0, 0, [], []), [], [], [], null);

    private static string TooEarly(DateTimeOffset? next) => "Banken erlauben nur wenige Abrufe am Tag. Damit dein Zugang nicht gesperrt wird, fragt die App nur alle acht Stunden, das nächste Mal"
        + (next is { } n ? $" ab {TimeZoneInfo.ConvertTime(n, Berlin).ToString("dd.MM., HH:mm", CultureInfo.InvariantCulture)} Uhr." : " später.");

    public async Task<IReadOnlyDictionary<string, decimal>> GetBalancesAsync(Guid accountId, CancellationToken cancellationToken) =>
        AccessOf(await RequireAsync(accountId, cancellationToken)).Balances;

    /// <summary>Der Kontostand des letzten Abrufs; jede Nachfrage zählte sonst auf die wenigen erlaubten Abrufe.</summary>
    public async Task<DateTimeOffset?> BalancesStoredAtAsync(Guid accountId, CancellationToken cancellationToken) =>
        AccessOf(await RequireAsync(accountId, cancellationToken)).BalancesAtUtc ?? throw new ExchangeSyncException("Der Kontostand ist noch nicht geladen.");

    private static IEnumerable<(string Currency, decimal Amount)> BalanceOf(JsonElement answer, string bank)
    {
        static int Rank(JsonElement b) => Array.IndexOf(BalanceTypes, BankJson.Text(b, "balance_type")) is var i && i < 0 ? BalanceTypes.Length : i;
        var known = BankJson.List(answer, "balances").Where(b => b.TryGetProperty("balance_amount", out _)).ToList();
        if (known.Count == 0) throw new FormatException($"{bank} hat keinen Kontostand genannt.");
        // Eine Bank nennt dasselbe Geld mehrfach (gebucht, verfügbar): je Währung zählt genau ein Eintrag.
        return known.Select(b => (Amount: b.GetProperty("balance_amount"), Rank: Rank(b))).GroupBy(b => (BankJson.Text(b.Amount, "currency") ?? "EUR").ToUpperInvariant())
            .Select(g => (g.Key, BankJson.Amount(g.OrderBy(b => b.Rank).First().Amount)));
    }

    private async Task<List<BankMoveEntry>> MovesAsync(IBankClient client, Guid accountId, string uid, Detail? detail, bool whole, DateOnly from, CancellationToken cancellationToken)
    {
        try
        {
            return await PagesAsync(whole ? "strategy=longest" : $"date_from={from:yyyy-MM-dd}");
        }
        catch (BankApiException ex) when (whole && !ex.SessionEnded && !ex.LimitReached)
        {
            // Der zweite Versuch ist für die Bank ein weiterer Abruf der Umsätze.
            if (!await fetches.TryTakeAsync([detail?.Identity is { } id ? BankFetchLimit.OfBankAccount(id) : BankFetchLimit.OfConnection(accountId)], clock.GetUtcNow(), sameFetch: true, cancellationToken)) throw;
            return await PagesAsync($"date_from={from:yyyy-MM-dd}");
        }

        async Task<List<BankMoveEntry>> PagesAsync(string query)
        {
            var (found, same, next) = (new List<BankMoveEntry>(), new Dictionary<string, int>(), (string?)null);
            for (var page = 0; page < MaxPages; page++)
            {
                var path = $"/accounts/{Uri.EscapeDataString(uid)}/transactions?{query}";
                var answer = await client.GetAsync(next is null ? path : $"{path}&continuation_key={Uri.EscapeDataString(next)}", cancellationToken);
                found.AddRange(BankJson.List(answer, "transactions").Select(t => MoveOf(t, accountId, detail, same)).OfType<BankMoveEntry>());
                next = BankJson.Text(answer, "continuation_key");
                if (string.IsNullOrEmpty(next)) break;
            }

            return found;
        }
    }

    /// <summary>Ein gebuchter Umsatz; Vorgemerktes kommt später mit anderem Betrag oder gar nicht und zählt nicht.</summary>
    private static BankMoveEntry? MoveOf(JsonElement t, Guid accountId, Detail? detail, Dictionary<string, int> same)
    {
        if (BankJson.Text(t, "status") is { } status && status != "BOOK") return null;
        if (!DateOnly.TryParse(BankJson.Text(t, "booking_date") ?? BankJson.Text(t, "value_date") ?? BankJson.Text(t, "transaction_date"), CultureInfo.InvariantCulture, out var day)) return null;
        if (!t.TryGetProperty("transaction_amount", out var money) || money.ValueKind != JsonValueKind.Object) return null;
        var outgoing = BankJson.Text(t, "credit_debit_indicator") == "DBIT";
        var amount = Math.Abs(BankJson.Amount(money)) * (outgoing ? -1 : 1);
        var currency = (BankJson.Text(money, "currency") ?? "EUR").ToUpperInvariant();

        // Ohne eigene Kennung der Bank unterscheidet die Reihenfolge gleiche Beträge desselben Tages. Der Text zählt nicht mit, weil Banken ihn nachträglich ändern.
        var reference = BankJson.Text(t, "entry_reference");
        if (string.IsNullOrWhiteSpace(reference))
        {
            var plain = string.Create(CultureInfo.InvariantCulture, $"{day:yyyy-MM-dd}|{amount}|{currency}");
            reference = $"{plain}|{same[plain] = same.GetValueOrDefault(plain) + 1}";
        }

        var key = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{detail?.Hash ?? detail?.Iban}|{reference}")));
        var other = outgoing ? "creditor" : "debtor";
        return new(key, new(accountId, day, amount, currency), new(
            t.TryGetProperty(other, out var party) ? BankJson.Text(party, "name") : null,
            string.Join(' ', BankJson.List(t, "remittance_information").Select(r => r.ValueKind == JsonValueKind.String ? r.GetString()!.Trim() : "").Where(r => r.Length > 0)) is { Length: > 0 } purpose ? purpose : null,
            t.TryGetProperty(other + "_account", out var account) ? BankJson.Text(account, "iban") : null, detail?.Iban,
            t.TryGetProperty("bank_transaction_code", out var kind) ? BankJson.Text(kind, "description") : null));
    }

    private static string? IbanOf(JsonElement account) => account.TryGetProperty("account_id", out var id) ? BankJson.Text(id, "iban") : null;

    private static string Simple(string name) => new([.. name.ToLowerInvariant().Where(char.IsLetterOrDigit)]);

    /// <summary>Banken, die zum Namen passen: der genaue Name geht vor, dann der Name als Teil.</summary>
    private static List<JsonElement> Matching(List<JsonElement> offered, string bank)
    {
        var wanted = Simple(bank);
        if (wanted.Length == 0) return [];
        var exact = offered.Where(b => Simple(BankJson.Text(b, "name")!) == wanted).Take(1).ToList();
        return exact.Count > 0 ? exact : offered.Where(b => Simple(BankJson.Text(b, "name")!).Contains(wanted, StringComparison.Ordinal)).ToList();
    }

    private async Task<BankKey?> KnownKeyAsync(Guid accountId, CancellationToken cancellationToken)
    {
        foreach (var provider in (string[])[SetupKey, ProviderKey])
            if (await store.GetCredentialAsync(accountId, provider, cancellationToken) is { } own) return KeyOf(own);
        if (await keys.EncryptedAsync(SharedKey, cancellationToken) is { } stored) return JsonSerializer.Deserialize<BankKey>(secrets.Unprotect(stored));
        // Verbindungen von früher, als der Schlüssel nur beim Konto lag.
        foreach (var provider in (string[])[ProviderKey, SetupKey])
            foreach (var other in await store.AccountsWithCredentialsAsync(provider, cancellationToken))
                if (await store.GetCredentialAsync(other, provider, cancellationToken) is { } shared) return KeyOf(shared);
        return null;
    }

    private static Dictionary<string, string> ParametersOf(string address)
    {
        var text = address.Trim();
        var query = text.Contains('?') ? text[(text.IndexOf('?') + 1)..] : text;
        return query.Split('#')[0].Split('&', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split('=', 2)).Where(p => p.Length == 2)
            .GroupBy(p => p[0]).ToDictionary(g => g.Key, g => Uri.UnescapeDataString(g.First()[1].Replace('+', ' ')));
    }

    private static async Task<T> FriendlyAsync<T>(Func<Task<T>> action)
    {
        try
        {
            return await action();
        }
        catch (BankApiException ex)
        {
            throw new ExchangeSyncException(ex.Message);
        }
        catch (Exception ex) when (ex is ArgumentException or CryptographicException)
        {
            throw new ExchangeSyncException("Die Schlüsseldatei lässt sich nicht lesen. Nimm die Datei mit der Endung „.pem“, die Enable Banking beim Anlegen heruntergeladen hat.");
        }
    }

    private async Task<ExchangeCredential> RequireAsync(Guid accountId, CancellationToken cancellationToken) =>
        await store.GetCredentialAsync(accountId, ProviderKey, cancellationToken) ?? throw new ExchangeSyncException("Dieses Konto ist noch nicht verbunden.");

    private BankKey KeyOf(ExchangeCredential c) => new(secrets.Unprotect(c.EncryptedApiKey), secrets.Unprotect(c.EncryptedSecret));

    private Access AccessOf(ExchangeCredential c) => JsonSerializer.Deserialize<Access>(secrets.Unprotect(c.EncryptedPassphrase))!;

    private async Task SaveAsync(Guid accountId, string provider, BankKey key, string rest, CancellationToken cancellationToken)
    {
        var c = await store.GetCredentialAsync(accountId, provider, cancellationToken) ?? new ExchangeCredential
        {
            AccountId = accountId, Provider = provider, CreatedAtUtc = clock.GetUtcNow(), EncryptedApiKey = "", EncryptedSecret = "", EncryptedPassphrase = "",
        };
        (c.EncryptedApiKey, c.EncryptedSecret, c.EncryptedPassphrase) = (secrets.Protect(key.ApplicationId), secrets.Protect(key.PrivateKey), secrets.Protect(rest));
        (c.LastSyncAtUtc, c.LastSyncSummary) = (null, null);
        await store.SaveCredentialAsync(c, cancellationToken);
    }
}
