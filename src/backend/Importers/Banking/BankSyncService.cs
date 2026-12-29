using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Application.Secrets;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Importers.Banking;

/// <param name="Waiting">Der Schlüssel ist gespeichert, die Anmeldung bei der Bank steht noch aus.</param>
/// <param name="ValidUntil">Bis dahin gilt die Freigabe; danach meldet man sich neu an.</param>
/// <param name="NewerCount">Bewegungen auf dem Konto, die jünger sind als die letzte Buchung in der App.</param>
/// <param name="NewestOn">Tag der jüngsten davon.</param>
public sealed record BankStatus(bool Configured, bool Waiting, DateTimeOffset? ValidUntil, DateTimeOffset? LastSyncAtUtc, string? Error, int NewerCount, DateOnly? NewestOn);

/// <summary>
/// Trade Republic über die gesetzliche Kontoschnittstelle (PSD2). Den Zugang vermittelt Enable Banking, die Anmeldung geschieht auf der Seite von Trade Republic; die App sieht
/// weder Telefonnummer noch PIN. Geliefert werden Guthaben, Betrag und Datum der Bewegungen, aber weder Depot noch Art der Buchung. Deshalb wird nichts importiert:
/// Buchungen kommen weiter aus dem Export, und die App sagt, wenn er veraltet ist.
/// </summary>
public sealed class BankSyncService(IExchangeSyncStore store, IImportStore importStore, ISecretProtector secrets, IBankClientFactory clients, TimeProvider clock) : IExchangeConnector
{
    public const string ProviderKey = "bank";
    /// <summary>Ein noch nicht bestätigter Zugang liegt getrennt, damit eine laufende Verbindung beim Erneuern weiter gilt.</summary>
    private const string SetupKey = "bank-setup";
    private const string Bank = "Trade Republic", Country = "DE";
    private const int MaxPages = 20, HistoryDays = 90;

    /// <summary>Banken buchen einen Handel oft erst Tage später; so lange gilt eine Bewegung noch als die schon bekannte Buchung.</summary>
    internal const int BookingDelayDays = 3;

    /// <summary>Kurz vor Ablauf bleibt Reserve, weil Banken die Höchstdauer verschieden runden.</summary>
    private static readonly TimeSpan Reserve = TimeSpan.FromHours(1);

    /// <summary>Gebuchtes Guthaben zuerst, dann verfügbares.</summary>
    private static readonly string[] BalanceTypes = ["ITBD", "CLBD", "XPCD", "ITAV", "CLAV"];

    private sealed record Access(string Session, DateTimeOffset ValidUntil, string[] Accounts, Dictionary<string, decimal> Balances, DateTimeOffset? BalancesAtUtc, DateOnly[] Bookings);

    public string Provider => ProviderKey;
    public string DisplayName => Bank;

    /// <summary>Ohne den Nutzer am Bildschirm erlauben Banken vier Abrufe am Tag.</summary>
    public TimeSpan RefreshEvery => TimeSpan.FromHours(6);
    public bool OnlyCash => true;

    /// <summary>Prüft den Schlüssel und nennt die Adresse, auf der man sich bei der Bank anmeldet. Ohne neuen Schlüssel gilt der gespeicherte.</summary>
    public async Task<string> StartAsync(Guid accountId, BankKey? key, CancellationToken cancellationToken)
    {
        if (!await importStore.AccountExistsAsync(accountId, cancellationToken)) throw new ExchangeSyncException("Das Konto existiert nicht.");
        key ??= await store.GetCredentialAsync(accountId, SetupKey, cancellationToken) is { } waiting ? KeyOf(waiting)
            : KeyOf(await RequireAsync(accountId, cancellationToken));
        key = new(key.ApplicationId.Trim(), key.PrivateKey.Trim());
        if (!Guid.TryParse(key.ApplicationId, out _)) throw new ExchangeSyncException("Die Kennung der Anwendung sieht nicht richtig aus. Sie ist der Dateiname der Schlüsseldatei ohne „.pem“.");

        return await FriendlyAsync(async () =>
        {
            var client = clients.Create(key);
            var app = await client.GetAsync("/application", cancellationToken);
            if (!string.Equals(BankJson.Text(app, "environment"), "PRODUCTION", StringComparison.OrdinalIgnoreCase))
                throw new ExchangeSyncException("Das ist eine Test-Anwendung („Sandbox“) ohne echte Banken. Lege bei Enable Banking eine mit „Production“ an.");
            if (app.TryGetProperty("active", out var active) && active.ValueKind == JsonValueKind.False)
                throw new ExchangeSyncException("Deine Anwendung ist noch nicht freigeschaltet. Klicke bei Enable Banking auf „Activate by linking accounts“ und wähle Trade Republic.");
            var redirect = BankJson.List(app, "redirect_urls").Select(u => u.GetString()).FirstOrDefault(u => !string.IsNullOrWhiteSpace(u))
                ?? throw new ExchangeSyncException("Deiner Anwendung fehlt die Rücksprung-Adresse.");

            var bank = BankJson.List(await client.GetAsync($"/aspsps?country={Country}&psu_type=personal", cancellationToken), "aspsps")
                .Where(b => BankJson.Text(b, "name")?.Contains(Bank, StringComparison.OrdinalIgnoreCase) == true).Select(b => (JsonElement?)b).FirstOrDefault()
                ?? throw new ExchangeSyncException("Enable Banking bietet Trade Republic gerade nicht an. Bitte später erneut versuchen.");
            var allowed = long.TryParse(BankJson.Text(bank, "maximum_consent_validity"), out var seconds) && seconds > Reserve.TotalSeconds * 2 ? TimeSpan.FromSeconds(seconds) : TimeSpan.FromDays(HistoryDays);
            var state = Guid.NewGuid().ToString();
            var started = await client.PostAsync("/auth", new
            {
                access = new { valid_until = (clock.GetUtcNow() + allowed - Reserve).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture) },
                aspsp = new { name = BankJson.Text(bank, "name"), country = Country },
                state, redirect_url = redirect, psu_type = "personal", language = "de",
            }, cancellationToken);
            var url = BankJson.Text(started, "url");
            // Die Adresse öffnet der Browser; nur eine echte Webadresse darf dort landen.
            if (!Uri.TryCreate(url, UriKind.Absolute, out var address) || address.Scheme != Uri.UriSchemeHttps) throw new ExchangeSyncException("Enable Banking hat keine Anmeldeseite genannt.");

            await SaveAsync(accountId, SetupKey, key, state, cancellationToken);
            return url!;
        });
    }

    /// <summary>Schließt die Anmeldung ab: <paramref name="address"/> ist die Adresse, auf der der Browser nach der Bestätigung gelandet ist.</summary>
    public async Task ConfirmAsync(Guid accountId, string address, CancellationToken cancellationToken)
    {
        var setup = await store.GetCredentialAsync(accountId, SetupKey, cancellationToken) ?? throw new ExchangeSyncException("Bitte zuerst die Anmeldung starten.");
        var answer = ParametersOf(address);
        if (answer.ContainsKey("error")) throw new ExchangeSyncException("Die Freigabe wurde abgebrochen. Du kannst die Anmeldung jederzeit neu starten.");
        if (!answer.TryGetValue("code", out var code) || code.Length == 0)
            throw new ExchangeSyncException("In der Adresse fehlt die Bestätigung. Kopiere die ganze Adresse aus der Adresszeile, sie enthält „code=“.");
        if (answer.GetValueOrDefault("state") != secrets.Unprotect(setup.EncryptedPassphrase)) throw new ExchangeSyncException("Diese Adresse gehört zu einer anderen Anmeldung. Bitte noch einmal starten.");

        var key = KeyOf(setup);
        var session = await FriendlyAsync(() => clients.Create(key).PostAsync("/sessions", new { code }, cancellationToken));
        var accounts = BankJson.List(session, "accounts").ToList();
        var uids = accounts.Select(a => BankJson.Text(a, "uid")).OfType<string>().ToArray();
        if (uids.Length == 0) throw new ExchangeSyncException("Trade Republic hat kein Konto freigegeben. Bitte noch einmal starten und dein Konto auswählen.");
        var until = session.TryGetProperty("access", out var access) && DateTimeOffset.TryParse(BankJson.Text(access, "valid_until"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at)
            ? at.ToUniversalTime() : clock.GetUtcNow().AddDays(HistoryDays);

        await SaveAsync(accountId, ProviderKey, key, JsonSerializer.Serialize(new Access(BankJson.Text(session, "session_id") ?? "", until, uids, [], null, [])), cancellationToken);
        await store.DeleteCredentialAsync(accountId, SetupKey, cancellationToken);
        if (accounts.Select(a => a.TryGetProperty("account_id", out var id) ? BankJson.Text(id, "iban") : null).FirstOrDefault(i => i is not null) is { } iban)
            await store.SetAccountIdentifierIfEmptyAsync(accountId, $"IBAN {iban}", cancellationToken);
    }

    public async Task<BankStatus> StatusAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var waiting = await store.GetCredentialAsync(accountId, SetupKey, cancellationToken) is not null;
        if (await store.GetCredentialAsync(accountId, ProviderKey, cancellationToken) is not { } credential) return new(false, waiting, null, null, null, 0, null);
        var access = AccessOf(credential);
        // Ohne eine einzige Buchung fehlt der ganze Export; das sagt schon das Konto selbst.
        var last = await store.LastBookingAsync(accountId, cancellationToken);
        var newer = last is { } l ? access.Bookings.Where(d => d > DateOnly.FromDateTime(l.UtcDateTime).AddDays(BookingDelayDays)).ToArray() : [];
        return new(true, waiting, access.ValidUntil, credential.LastSyncAtUtc, SyncSummary.ErrorOf(credential.LastSyncSummary), newer.Length, newer.Length == 0 ? null : newer.Max());
    }

    /// <summary>Entfernt Schlüssel und Freigabe; die Freigabe wird auch bei der Bank beendet, soweit sie erreichbar ist.</summary>
    public async Task<bool> RemoveAsync(Guid accountId, CancellationToken cancellationToken)
    {
        if (await store.GetCredentialAsync(accountId, ProviderKey, cancellationToken) is { } credential)
        {
            try
            {
                await clients.Create(KeyOf(credential)).DeleteAsync($"/sessions/{Uri.EscapeDataString(AccessOf(credential).Session)}", cancellationToken);
            }
            catch (Exception ex) when (ex is BankApiException or HttpRequestException or CryptographicException)
            {
                // Ohne den Schlüssel, den die App gleich löscht, nützt die Freigabe niemandem mehr; sie endet spätestens von selbst.
            }
        }

        var setup = await store.DeleteCredentialAsync(accountId, SetupKey, cancellationToken);
        return await store.DeleteCredentialAsync(accountId, ProviderKey, cancellationToken) || setup;
    }

    public async Task<ExchangeSyncResult> SyncAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var credential = await RequireAsync(accountId, cancellationToken);
        var (now, access) = (clock.GetUtcNow(), AccessOf(credential));
        credential.LastSyncAtUtc = now;
        try
        {
            if (now >= access.ValidUntil) throw new BankApiException("EXPIRED_SESSION", "Die Freigabe ist abgelaufen. Bitte die Verbindung erneuern.");
            var client = clients.Create(KeyOf(credential));
            var (balances, bookings) = (new Dictionary<string, decimal>(), new List<DateOnly>());
            foreach (var uid in access.Accounts)
            {
                foreach (var (currency, amount) in BalanceOf(await client.GetAsync($"/accounts/{Uri.EscapeDataString(uid)}/balances", cancellationToken)))
                    balances[currency] = balances.GetValueOrDefault(currency) + amount;
                bookings.AddRange(await BookingsAsync(client, uid, DateOnly.FromDateTime(now.UtcDateTime).AddDays(-HistoryDays + 1), cancellationToken));
            }

            credential.EncryptedPassphrase = secrets.Protect(JsonSerializer.Serialize(access with { Balances = balances, BalancesAtUtc = now, Bookings = [.. bookings] }));
            var result = new ExchangeSyncResult(new ImportReport(0, 0, 0, 0, [], []), [], [], [], null);
            credential.LastSyncSummary = SyncSummary.Succeeded(result);
            await store.SaveCredentialAsync(credential, cancellationToken);
            return result;
        }
        catch (Exception ex) when (ex is BankApiException or FormatException)
        {
            credential.LastSyncSummary = SyncSummary.Failed(ex.Message);
            await store.SaveCredentialAsync(credential, cancellationToken);
            throw new ExchangeSyncException(ex.Message);
        }
    }

    public async Task<IReadOnlyDictionary<string, decimal>> GetBalancesAsync(Guid accountId, CancellationToken cancellationToken) =>
        AccessOf(await RequireAsync(accountId, cancellationToken)).Balances;

    /// <summary>Der Kontostand des letzten Abrufs; jede Nachfrage zählte sonst auf die wenigen erlaubten Abrufe.</summary>
    public async Task<DateTimeOffset?> BalancesStoredAtAsync(Guid accountId, CancellationToken cancellationToken) =>
        AccessOf(await RequireAsync(accountId, cancellationToken)).BalancesAtUtc ?? throw new ExchangeSyncException("Der Kontostand ist noch nicht geladen.");

    private static IEnumerable<(string Currency, decimal Amount)> BalanceOf(JsonElement answer)
    {
        static int Rank(JsonElement b) => Array.IndexOf(BalanceTypes, BankJson.Text(b, "balance_type")) is var i && i < 0 ? BalanceTypes.Length : i;
        var known = BankJson.List(answer, "balances").Where(b => b.TryGetProperty("balance_amount", out _)).ToList();
        if (known.Count == 0) throw new FormatException("Trade Republic hat keinen Kontostand genannt.");
        // Eine Bank nennt dasselbe Geld mehrfach (gebucht, verfügbar): je Währung zählt genau ein Eintrag.
        return known.Select(b => (Amount: b.GetProperty("balance_amount"), Rank: Rank(b))).GroupBy(b => (BankJson.Text(b.Amount, "currency") ?? "EUR").ToUpperInvariant())
            .Select(g => (g.Key, BankJson.Amount(g.OrderBy(b => b.Rank).First().Amount)));
    }

    private static async Task<List<DateOnly>> BookingsAsync(IBankClient client, string uid, DateOnly from, CancellationToken cancellationToken)
    {
        var (days, next) = (new List<DateOnly>(), (string?)null);
        for (var page = 0; page < MaxPages; page++)
        {
            var path = $"/accounts/{Uri.EscapeDataString(uid)}/transactions?date_from={from:yyyy-MM-dd}";
            var answer = await client.GetAsync(next is null ? path : $"{path}&continuation_key={Uri.EscapeDataString(next)}", cancellationToken);
            foreach (var t in BankJson.List(answer, "transactions"))
                if (DateOnly.TryParse(BankJson.Text(t, "booking_date") ?? BankJson.Text(t, "transaction_date"), CultureInfo.InvariantCulture, out var day)) days.Add(day);
            next = BankJson.Text(answer, "continuation_key");
            if (string.IsNullOrEmpty(next)) break;
        }

        return days;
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
