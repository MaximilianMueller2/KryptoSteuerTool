using KryptoSteuer.Api.Exchanges;
using KryptoSteuer.Api.Wealth;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Finance;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Application.Privacy;
using KryptoSteuer.Application.Secrets;
using KryptoSteuer.Importers.Banking;

namespace KryptoSteuer.Api.Privacy;

/// <param name="Accesses">Konten, die Daten abholen.</param>
/// <param name="Services">Kennungen der Dienste, für die ein Schlüssel oder eine Adresse hinterlegt ist, z. B. <c>anthropic</c>.</param>
/// <param name="AiConsent">Eigene Finanzfragen an eine KI sind erlaubt; Anbieter und Zeitpunkt.</param>
public sealed record PrivacyView(IReadOnlyList<StoredGroup> Stored, IReadOnlyList<StoredAccess> Accesses, IReadOnlyList<string> Services, AiConsent? AiConsent);

/// <summary>Auskunft, Widerruf und Löschung für die ganze App.</summary>
public sealed class PrivacyService(
    IPersonalDataStore data, IExchangeSyncStore credentials, IServiceKeyStore keys, BankSyncService bank, MoneyAiService money, ExchangeHub hub, ImportGate gate, DailyPriceState prices, TimeProvider clock)
{
    public async Task<PrivacyView> ViewAsync(CancellationToken cancellationToken) => new(
        await data.CountAsync(cancellationToken), await data.AccessesAsync(cancellationToken),
        [.. (await keys.NamesAsync(cancellationToken)).Order(StringComparer.Ordinal)], (await money.GetAsync(cancellationToken)).Consent);

    /// <summary>Beendet jede Verbindung nach außen: Freigaben der Banken, Schlüssel aller Börsen und Dienste, Einwilligung für die KI. Buchungen bleiben.</summary>
    public async Task RevokeAsync(CancellationToken cancellationToken)
    {
        foreach (var account in (await data.AccessesAsync(cancellationToken)).GroupBy(a => a.AccountId))
        {
            // Nur hier wird die Freigabe auch bei der Bank beendet, nicht bloß der Schlüssel gelöscht.
            await bank.RemoveAsync(account.Key, cancellationToken);
            foreach (var provider in account.Select(a => a.Provider).Distinct()) await credentials.DeleteCredentialAsync(account.Key, provider, cancellationToken);
            await hub.ForgetAsync(account.Key, cancellationToken);
        }

        foreach (var name in await keys.NamesAsync(cancellationToken)) await keys.SaveAsync(name, null, clock.GetUtcNow(), cancellationToken);
        if ((await money.GetAsync(cancellationToken)).Consent is not null) await money.RevokeAsync(cancellationToken);
    }

    public async Task EraseAsync(CancellationToken cancellationToken)
    {
        await RevokeAsync(cancellationToken);
        // Ein laufender Import darf nicht in die leere Datenbank hineinschreiben.
        await gate.RunAsync(async () =>
        {
            await data.EraseAsync(cancellationToken);
            return true;
        }, cancellationToken);
        prices.Forget();
    }
}
