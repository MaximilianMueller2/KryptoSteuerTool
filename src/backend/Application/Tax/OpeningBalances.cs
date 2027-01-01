using KryptoSteuer.Application.Prices;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Model;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Application.Tax;

/// <summary>
/// Coins, die laut Rohzeile <paramref name="RawRecordId"/> da waren, ohne dass die Quelle einen Zugang nennt: vor der ersten Buchung oder später
/// (dann seit der Zeile <paramref name="PreviousRawRecordId"/>). Eine negative Menge ist verschwunden, ohne dass eine Buchung es nennt.
/// </summary>
/// <param name="AllAreas">Die Quelle hat alle Bereiche des Coins (Spot und Futures) und alle anderen Buchungen schon verrechnet; die Menge gilt, wie sie ist.</param>
public sealed record CoinOpening(
    Guid RawRecordId, string Symbol, decimal Quantity, OpeningOrigin Origin = OpeningOrigin.BeforeExport, Guid? PreviousRawRecordId = null, bool AllAreas = false);

/// <summary>Port: Quelle, deren Rohdaten den Bestand nach jeder Buchung nennen. Neue Quelle: implementieren und in <c>AddImporters</c> registrieren.</summary>
public interface IOpeningBalanceReader
{
    string Source { get; }

    /// <summary>Anfang der externen ID der Zeilen, die einen Bestand nennen.</summary>
    string ExternalIdPrefix { get; }

    /// <summary>Weitere Quellen, deren Rohzeilen dieselben Konten beschreiben (z. B. der Abruf neben der Datei); <see cref="Read"/> bekommt sie mit.</summary>
    IReadOnlyList<(string Source, string ExternalIdPrefix)> Companions => [];

    /// <summary>Anfangsbestände und spätere Zugänge ohne Buchung eines Kontos aus allen seinen Dateien zusammen; ein älterer Export ersetzt so automatisch den späteren Anfangsbestand.</summary>
    /// <param name="records">Rohzeilen dieser Quelle und der <see cref="Companions"/>.</param>
    /// <param name="moves">Was gültige Buchungen aus allen anderen Quellen auf dem Konto bewegten.</param>
    IReadOnlyList<CoinOpening> Read(IReadOnlyCollection<RawRecord> records, IReadOnlyList<CoinMove> moves);

    /// <summary>Alle Zeilen eines Kontos aus allen seinen Dateien, älteste zuerst, mit dem genannten Bestand (für die Spur eines Coins).</summary>
    IReadOnlyList<SourceRow> Rows(IEnumerable<RawRecord> records);
}

/// <summary>Bewegung eines Coins durch eine gültige Buchung: Zugang positiv, Abgang negativ.</summary>
public sealed record CoinMove(string Source, string? ExternalId, TransactionType Type, DateTimeOffset TimestampUtc, string Symbol, decimal Amount);

/// <summary>Rohzeile mit dem Konto, zu dem sie gehört.</summary>
public sealed record AccountRawRecord(Guid AccountId, RawRecord Record);

/// <summary>
/// Bestände ohne Kauf in den Daten für die Steuer-Engine (vor der ersten Buchung oder später dazugekommen): USD-Stablecoins sind so gut wie Dollar und werden ohne Rückfrage zum EZB-Kurs angesetzt, bei allen anderen Coins
/// entscheidet der Nutzer (Kaufdatum, Betrag oder Kurs des ersten bekannten Tags).
/// </summary>
public static class OpeningBalances
{
    public static IReadOnlyList<OpeningBalance> Build(
        IReadOnlyCollection<IOpeningBalanceReader> readers, IReadOnlyCollection<AccountRawRecord> records, IReadOnlyList<Transaction> transactions,
        IReadOnlyDictionary<Guid, Asset> assets, IReadOnlyCollection<OpeningBalanceDecision> decisions, IReadOnlyCollection<ReviewDecision>? reviewed = null)
    {
        var byRaw = transactions.SelectMany(t => t.RawRecordIds.Select(id => (id, t))).GroupBy(x => x.id).ToDictionary(g => g.Key, g => g.First().t);
        var coins = assets.Values.Where(a => a.Class is AssetClass.Crypto or AssetClass.Stablecoin)
            .GroupBy(a => a.Symbol, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);
        var result = new List<OpeningBalance>();
        foreach (var reader in readers)
        {
            bool Reads(RawRecord r) => r.Source == reader.Source || reader.Companions.Any(c => c.Source == r.Source && r.ExternalId?.StartsWith(c.ExternalIdPrefix, StringComparison.Ordinal) == true);
            foreach (var account in records.Where(r => Reads(r.Record)).GroupBy(r => r.AccountId).Where(a => a.Any(r => r.Record.Source == reader.Source)))
            {
                // Ignorierte Buchungen (Umbuchungen, doppelt gespeicherte) bewegen nichts.
                var moves = transactions.Where(t => t.AccountId == account.Key && t.Source != reader.Source && t.Status != TransactionStatus.Ignored)
                    .SelectMany(t => t.Legs.Where(l => assets.ContainsKey(l.AssetId)).Select(l =>
                        new CoinMove(t.Source, t.ExternalId, t.Type, t.TimestampUtc, assets[l.AssetId].Symbol, l.Direction == LegDirection.In ? l.Amount : -l.Amount))).ToList();
                foreach (var o in reader.Read([.. account.Select(r => r.Record)], moves))
                {
                    if (!byRaw.TryGetValue(o.RawRecordId, out var first)) continue;
                    var leg = first.Legs.FirstOrDefault(l => assets.TryGetValue(l.AssetId, out var a) && a.Symbol.Equals(o.Symbol, StringComparison.OrdinalIgnoreCase));
                    // Interne Umbuchungen haben keine Beine; dann zählt das Kürzel.
                    if ((leg?.AssetId ?? (coins.TryGetValue(o.Symbol, out var known) ? known : null)) is not { } asset) continue;
                    var held = first.TimestampUtc;
                    var quantity = o.Quantity;
                    var after = o.PreviousRawRecordId is { } p && byRaw.TryGetValue(p, out var previous) ? previous.TimestampUtc : (DateTimeOffset?)null;
                    if (o.AllAreas)
                    {
                        Add(result, new OpeningBalance(account.Key, asset, quantity, held, null, o.Origin, after));
                        continue;
                    }

                    if (o.Origin == OpeningOrigin.BeforeExport)
                    {
                        // Kennt die App ältere Buchungen des Coins aus einer anderen Quelle, erklären sie den Bestand; er käme sonst doppelt vor.
                        var older = transactions.Where(t => t.AccountId == account.Key && t.TimestampUtc < held && t.Legs.Any(l => l.AssetId == asset)).ToList();
                        // Bei Dollar-Stablecoins gehören ältere Buchungen meist zu Futures: Ihr Saldo sagt nichts über den Bestand im Spot-Bereich.
                        if (older.Count > 0 && IsAutomatic(assets[asset])) continue;
                        quantity = Rest(quantity, older, asset);
                    }
                    else
                    {
                        // Dollar-Stablecoins wandern ständig zwischen Spot und Futures, samt Gewinnen: Das ist kein fehlender Kauf.
                        if (IsAutomatic(assets[asset])) continue;
                        quantity = Rest(quantity, transactions.Where(t => t.AccountId == account.Key && t.Source != reader.Source && t.Status != TransactionStatus.Ignored && t.TimestampUtc < SecondAfter(held)
                            && (after is null || t.TimestampUtc >= after)), asset);
                    }

                    if (quantity <= 0) continue;
                    Add(result, new OpeningBalance(account.Key, asset, quantity, held, null, o.Origin, after));
                }
            }
        }

        // Bestätigte Buchungen wertet die Engine nicht aus. Brachten sie Coins, dürfen die nicht einfach verschwinden.
        var acknowledged = (reviewed ?? []).Where(d => d.Kind == ReviewDecisionKind.Acknowledged).Select(d => d.TransactionId).ToHashSet();
        foreach (var t in transactions.Where(t => t.Status == TransactionStatus.NeedsReview && acknowledged.Contains(t.Id)))
            foreach (var leg in t.Legs.Where(l => l is { IsFee: false, Direction: LegDirection.In, Amount: > 0 }))
                if (assets.TryGetValue(leg.AssetId, out var a) && a.Class == AssetClass.Crypto)
                    Add(result, new OpeningBalance(t.AccountId, leg.AssetId, leg.Amount, t.TimestampUtc, null, OpeningOrigin.ReviewedBooking));

        var decided = decisions.Where(d => !d.Unexplained).ToDictionary(d => (d.AccountId, d.AssetId, d.HeldAtUtc));
        return
        [
            .. result.Select(o => o with
            {
                Purchase = o.Quantity < 0 ? null : decided.TryGetValue((o.AccountId, o.AssetId, o.HeldAtUtc), out var d) && d.Quantity == o.Quantity ? PurchaseOf(d)
                    : IsAutomatic(assets[o.AssetId]) ? OpeningPurchase.Estimate : null,
            }),
            .. decisions.Where(d => d.Unexplained && assets.ContainsKey(d.AssetId))
                .Select(d => new OpeningBalance(d.AccountId, d.AssetId, d.Quantity, d.HeldAtUtc, PurchaseOf(d), OpeningOrigin.Unexplained)),
        ];
    }

    /// <summary>Dateien nennen nur ganze Sekunden, der Abruf auch Bruchteile: Was in derselben Sekunde geschah, zählt als davor.</summary>
    private static DateTimeOffset SecondAfter(DateTimeOffset at) => at.Ticks % TimeSpan.TicksPerSecond == 0 ? at.AddSeconds(1) : at.AddTicks(1);

    /// <summary>Was nach den bekannten Buchungen von der Menge unerklärt bleibt; Rundungsreste zählen nicht.</summary>
    private static decimal Rest(decimal quantity, IEnumerable<Transaction> known, Guid asset)
    {
        var explained = known.SelectMany(t => t.Legs).Where(l => l.AssetId == asset).Sum(l => l.Direction == LegDirection.In ? l.Amount : -l.Amount);
        var rest = quantity - Math.Max(0m, explained);
        return rest > quantity * 0.000001m ? rest : 0m;
    }

    /// <summary>Mehrere Zugänge eines Coins zum selben Zeitpunkt sind eine Frage; Verschwundenes bleibt getrennt davon.</summary>
    private static void Add(List<OpeningBalance> result, OpeningBalance o)
    {
        var i = result.FindIndex(r => r.AccountId == o.AccountId && r.AssetId == o.AssetId && r.HeldAtUtc == o.HeldAtUtc && (r.Quantity < 0) == (o.Quantity < 0));
        if (i < 0) result.Add(o);
        else result[i] = result[i] with { Quantity = result[i].Quantity + o.Quantity };
    }

    public static bool IsAutomatic(Asset asset) => asset.Class == AssetClass.Stablecoin && PriceService.UsdPegged.Contains(asset.Symbol);

    /// <summary>Ein Kaufdatum gilt ab 12 Uhr deutscher Zeit (Kurs mittags), aber nie nach dem Zeitpunkt, zu dem die Coins nachweislich da waren.</summary>
    private static OpeningPurchase PurchaseOf(OpeningBalanceDecision d)
    {
        DateTimeOffset? at = d.AcquiredOn is { } day ? BerlinTime.ToUtc(day, new TimeOnly(12, 0)) : null;
        return new OpeningPurchase(at > d.HeldAtUtc ? d.HeldAtUtc : at, d.CostEur);
    }
}
