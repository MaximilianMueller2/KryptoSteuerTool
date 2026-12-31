using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Model;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Application.Wealth;

/// <summary>
/// Bestand je Konto und Asset, Tag für Tag aus den Buchungen fortgeschrieben. Anders als die Lots der Steuer kennt er Futures-Ergebnisse,
/// und er braucht weder Kurse noch geklärte Prüfpunkte.
/// </summary>
/// <param name="counts">Assets, die mitgeführt werden.</param>
/// <param name="ownTransfers">Abgänge, die laut Nutzer auf ein eigenes Konto gingen: Buchung und Zielkonto.</param>
/// <param name="unexplained">Meldet jede Änderung, die keine Buchung erklärt.</param>
internal sealed class StockBook(Func<Guid, bool> counts, IReadOnlyDictionary<Guid, Guid>? ownTransfers, Action<(Guid Account, Guid Asset), decimal>? unexplained = null)
{
    public Dictionary<(Guid Account, Guid Asset), decimal> Balance { get; } = [];

    /// <summary>Anfangsbestände, zu denen es keine Buchung gibt, und was ohne Buchung verschwand.</summary>
    public static ILookup<DateOnly, OpeningBalance> ByDay(IEnumerable<OpeningBalance> openings) =>
        openings.Where(o => o.Origin is OpeningOrigin.BeforeExport or OpeningOrigin.MissingRows or OpeningOrigin.OtherArea
            or OpeningOrigin.FuturesWallet or OpeningOrigin.FuturesLost).ToLookup(o => BerlinTime.DateOf(o.HeldAtUtc));

    public void Day(IEnumerable<OpeningBalance> openings, IEnumerable<Transaction> transactions)
    {
        var touched = new HashSet<(Guid, Guid)>();
        foreach (var o in openings.Where(o => counts(o.AssetId)))
        {
            Correct((o.AccountId, o.AssetId), o.Quantity);
            touched.Add((o.AccountId, o.AssetId));
        }

        foreach (var t in transactions)
            foreach (var leg in t.Legs.Where(l => counts(l.AssetId)))
            {
                Add(t.AccountId, leg, leg.Direction == LegDirection.In ? leg.Amount : -leg.Amount);
                if (OwnTarget(t, leg) is { } target) Add(target, leg, leg.Amount);
            }

        // Mehr abgegangen als da war: Der Zugang fehlt in den Daten.
        foreach (var key in touched)
            if (Balance[key] < 0) Correct(key, -Balance[key]);

        void Add(Guid account, TransactionLeg leg, decimal amount)
        {
            Balance[(account, leg.AssetId)] = Balance.GetValueOrDefault((account, leg.AssetId)) + amount;
            touched.Add((account, leg.AssetId));
        }
    }

    public void Correct((Guid Account, Guid Asset) key, decimal amount)
    {
        Balance[key] = Balance.GetValueOrDefault(key) + amount;
        unexplained?.Invoke(key, amount);
    }

    public Guid? OwnTarget(Transaction t, TransactionLeg leg) =>
        !leg.IsFee && leg.Direction == LegDirection.Out && ownTransfers is { } own && own.TryGetValue(t.Id, out var target) ? target : null;

    /// <summary>Bestand nach allen Buchungen.</summary>
    public static IReadOnlyDictionary<(Guid Account, Guid Asset), decimal> Final(
        IEnumerable<Transaction> transactions, IEnumerable<OpeningBalance> openings, IReadOnlyDictionary<Guid, Guid>? ownTransfers, Func<Guid, bool> counts)
    {
        var book = new StockBook(counts, ownTransfers);
        var opened = ByDay(openings);
        var booked = transactions.Where(t => t.Status != TransactionStatus.Ignored).OrderBy(t => t.TimestampUtc).ToLookup(t => BerlinTime.DateOf(t.TimestampUtc));
        foreach (var day in opened.Select(g => g.Key).Union(booked.Select(g => g.Key)).Order()) book.Day(opened[day], booked[day]);
        return book.Balance;
    }
}
