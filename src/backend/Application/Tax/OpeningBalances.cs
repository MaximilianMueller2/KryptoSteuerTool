using KryptoSteuer.Application.Prices;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Model;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Application.Tax;

/// <summary>Bestand eines Coins unmittelbar vor seiner ersten Buchung, gelesen aus der Rohzeile <paramref name="RawRecordId"/>.</summary>
public sealed record CoinOpening(Guid RawRecordId, string Symbol, decimal Quantity);

/// <summary>Port: Quelle, deren Rohdaten den Bestand nach jeder Buchung nennen. Neue Quelle: implementieren und in <c>AddImporters</c> registrieren.</summary>
public interface IOpeningBalanceReader
{
    string Source { get; }

    /// <summary>Anfang der externen ID der Zeilen, die einen Bestand nennen.</summary>
    string ExternalIdPrefix { get; }

    /// <summary>Anfangsbestände eines Kontos aus allen seinen Dateien zusammen; ein älterer Export ersetzt so automatisch den späteren Anfangsbestand.</summary>
    IReadOnlyList<CoinOpening> Read(IEnumerable<RawRecord> records);
}

/// <summary>Rohzeile mit dem Konto, zu dem sie gehört.</summary>
public sealed record AccountRawRecord(Guid AccountId, RawRecord Record);

/// <summary>
/// Anfangsbestände für die Steuer-Engine: USD-Stablecoins sind so gut wie Dollar und werden ohne Rückfrage zum EZB-Kurs angesetzt, bei allen anderen Coins
/// entscheidet der Nutzer (Kaufdatum, Betrag oder Kurs des ersten bekannten Tags).
/// </summary>
public static class OpeningBalances
{
    public static IReadOnlyList<OpeningBalance> Build(
        IReadOnlyCollection<IOpeningBalanceReader> readers, IReadOnlyCollection<AccountRawRecord> records, IReadOnlyList<Transaction> transactions,
        IReadOnlyDictionary<Guid, Asset> assets, IReadOnlyCollection<OpeningBalanceDecision> decisions)
    {
        if (records.Count == 0) return [];
        var byRaw = transactions.SelectMany(t => t.RawRecordIds.Select(id => (id, t))).GroupBy(x => x.id).ToDictionary(g => g.Key, g => g.First().t);
        var decided = decisions.ToDictionary(d => (d.AccountId, d.AssetId));
        var result = new List<OpeningBalance>();
        foreach (var reader in readers)
            foreach (var account in records.Where(r => r.Record.Source == reader.Source).GroupBy(r => r.AccountId))
                foreach (var o in reader.Read(account.Select(r => r.Record)))
                {
                    if (!byRaw.TryGetValue(o.RawRecordId, out var first)) continue;
                    var leg = first.Legs.FirstOrDefault(l => assets.TryGetValue(l.AssetId, out var a) && a.Symbol.Equals(o.Symbol, StringComparison.OrdinalIgnoreCase));
                    if (leg is null || result.Any(r => r.AccountId == account.Key && r.AssetId == leg.AssetId)) continue;
                    // Kennt die App ältere Buchungen des Coins aus einer anderen Quelle, erklären sie den Bestand; er käme sonst doppelt vor.
                    if (transactions.Any(t => t.AccountId == account.Key && t.TimestampUtc < first.TimestampUtc && t.Legs.Any(l => l.AssetId == leg.AssetId))) continue;

                    var held = first.TimestampUtc;
                    result.Add(new OpeningBalance(account.Key, leg.AssetId, o.Quantity, held,
                        decided.TryGetValue((account.Key, leg.AssetId), out var d) && d.Quantity == o.Quantity && d.HeldAtUtc == held ? PurchaseOf(d)
                        : IsAutomatic(assets[leg.AssetId]) ? OpeningPurchase.Estimate : null));
                }

        return result;
    }

    public static bool IsAutomatic(Asset asset) => asset.Class == AssetClass.Stablecoin && PriceService.UsdPegged.Contains(asset.Symbol);

    /// <summary>Ein Kaufdatum gilt ab 12 Uhr deutscher Zeit (Kurs mittags), aber nie nach dem Zeitpunkt, zu dem die Coins nachweislich da waren.</summary>
    private static OpeningPurchase PurchaseOf(OpeningBalanceDecision d)
    {
        DateTimeOffset? at = d.AcquiredOn is { } day ? BerlinTime.ToUtc(day, new TimeOnly(12, 0)) : null;
        return new OpeningPurchase(at > d.HeldAtUtc ? d.HeldAtUtc : at, d.CostEur);
    }
}
