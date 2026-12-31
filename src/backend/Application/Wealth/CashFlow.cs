using KryptoSteuer.Application.Banking;
using KryptoSteuer.Application.Finance;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Application.Wealth;

/// <summary>Kartenzahlung laut Export eines Brokers; negativ heißt bezahlt, positiv erstattet. Für die Steuer zählt sie nicht.</summary>
public sealed record CardPayment(Guid AccountId, DateTimeOffset AtUtc, decimal Amount)
{
    /// <summary>Kennung der Rohzeile.</summary>
    public string? Key { get; init; }
    public string? Merchant { get; init; }
    /// <summary>Branchencode (MCC).</summary>
    public string? Code { get; init; }
}

/// <summary>Geldfluss eines Monats in Euro; alle Beträge sind positiv, bei Steuern und Ausgaben überwiegen negativ die Erstattungen.</summary>
/// <param name="Month">Erster Tag des Monats, Berliner Kalender.</param>
public sealed record CashFlowMonth(DateOnly Month)
{
    /// <summary>Eingänge auf Bankkonten ohne eigene Überweisungen.</summary>
    public decimal Income { get; init; }
    /// <summary>Abgänge von Bankkonten ohne eigene Überweisungen, dazu Kartenzahlungen beim Broker.</summary>
    public decimal Spending { get; init; }
    public decimal Dividends { get; init; }
    public decimal Interest { get; init; }
    /// <summary>Staking, Airdrops, Boni und Geschenke des Anbieters.</summary>
    public decimal Rewards { get; init; }
    public decimal Fees { get; init; }
    /// <summary>Vom Broker einbehaltene Steuern abzüglich Erstattungen.</summary>
    public decimal Taxes { get; init; }
    /// <summary>Euro, die von außen auf Depots und Börsen kamen, auch vom eigenen Bankkonto.</summary>
    public decimal PaidIn { get; init; }
    public decimal PaidOut { get; init; }
}

/// <param name="Months">Alle Monate vom ersten bis heute, auch leere.</param>
/// <param name="BankSince">Erster bekannter Umsatz eines Bankkontos; davor fehlen Einnahmen und Ausgaben.</param>
/// <param name="HasCards">Ausgaben enthalten Kartenzahlungen aus dem Export eines Brokers.</param>
/// <param name="WithoutValue">Buchungen ohne Kurs oder in fremder Währung; sie zählen nicht mit.</param>
public sealed record CashFlowView(IReadOnlyList<CashFlowMonth> Months, DateOnly? BankSince, bool HasCards, int WithoutValue)
{
    /// <summary>Frühere Kurse werden noch geladen; gleich noch einmal fragen.</summary>
    public bool Refreshing { get; init; }
}

public enum CostKind { Fee, Funding, Tax }

/// <summary>Gebühr, Funding oder einbehaltene Steuer eines Kontos; negativ heißt erhalten oder erstattet.</summary>
public sealed record AccountCost(Guid AccountId, DateOnly Day, CostKind Kind, decimal Eur);

public sealed record CashFlowInput(IReadOnlyList<Transaction> Transactions, IReadOnlyDictionary<Guid, Asset> Assets, DateOnly Today)
{
    /// <summary>Bankkonten. Umsätze anderer Konten zählen nicht: Dort nennen die Buchungen dasselbe genauer.</summary>
    public IReadOnlySet<Guid> Banks { get; init; } = new HashSet<Guid>();
    public IReadOnlyList<BankMoveEntry> Moves { get; init; } = [];
    public IReadOnlyList<CardPayment> Cards { get; init; } = [];
    /// <summary>Weitere eigene Konten je IBAN, z. B. aus der Kennung eines angelegten Kontos.</summary>
    public IReadOnlyDictionary<string, Guid> OwnIbans { get; init; } = new Dictionary<string, Guid>();
    internal Finance.NameBook Names { get; } = new();
}

/// <summary>Woran eine eigene Überweisung erkannt ist: am Gegenkonto, am gleichen Betrag am selben Tag oder am gleichen Betrag wenige Tage versetzt.</summary>
public enum OwnMoveBasis { Iban, SameDay, Later }

/// <param name="Other">Das andere eigene Konto, falls bekannt.</param>
/// <param name="OtherDay">Buchungstag dort; <c>null</c>, solange die Gegenbuchung fehlt.</param>
/// <param name="Likely">Nur Betrag und Zeitraum passen, sonst spricht nichts dafür.</param>
public sealed record OwnMove(Guid? Other, DateOnly? OtherDay, OwnMoveBasis Basis, bool Likely);

/// <summary>
/// Fasst Buchungen, Bankumsätze und Kartenzahlungen zu Einnahmen, Ausgaben, Erträgen und Kosten je Monat zusammen. Geld, das nur zwischen eigenen Konten wandert, zählt nie als Einnahme oder Ausgabe.
/// Handel, Futures und Kursgewinne gehören zum Gewinn und stehen im Verlauf. Reine Funktion, nur Anzeige.
/// </summary>
public static class CashFlow
{
    /// <summary>So viele Banktage darf eine Überweisung zwischen zwei eigenen Konten unterwegs sein; Wochenenden kommen dazu.</summary>
    private const int TransferDays = 3;
    /// <summary>Broker schreiben sofort gut, die Bank bucht nach Wochenende oder Feiertag: Der Eingang darf auch vor dem Abgang stehen.</summary>
    private const int EarlyDays = 2;
    /// <summary>Für einen Tag ohne Tageskurs gilt der letzte davor, höchstens so viele Tage alt.</summary>
    private const int PriceDays = 3;

    private enum Bucket { Income, Spending, Dividends, Interest, Rewards, Fees, Taxes, PaidIn, PaidOut }

    /// <summary>Eine Seite einer möglichen eigenen Überweisung.</summary>
    /// <param name="Partner">Bankumsatz mit bekanntem fremdem Gegenkonto.</param>
    private sealed record Side(Guid Account, DateOnly Day, decimal Amount, bool Bank, bool Partner, string? Key = null)
    {
        /// <summary>Genauer Zeitpunkt; Banken nennen nur den Tag.</summary>
        public DateTimeOffset? AtUtc { get; init; }
        /// <summary>Name oder Zweck spricht fürs Sparen oder nennt einen Broker.</summary>
        public bool Hint { get; init; }
        /// <summary>Einkauf, Miete und Ähnliches: Ein gleicher Betrag anderswo ist dann Zufall.</summary>
        public bool Everyday { get; init; }
        /// <summary>Zählt weder als Einnahme noch als Ausgabe.</summary>
        public bool Own { get; set; }
        public OwnMove? Found { get; set; }
        public bool Paired { get; set; }
    }

    /// <summary>Coins, deren Tageskurs gebraucht wird, mit erstem und letztem Tag.</summary>
    public static IReadOnlyDictionary<string, (DateOnly From, DateOnly To)> Needs(IReadOnlyList<Transaction> transactions, IReadOnlyDictionary<Guid, Asset> assets) =>
        RangesOf(Entries(transactions).Select(e => (e.Day, e.Leg)), assets);

    private static Dictionary<string, (DateOnly From, DateOnly To)> RangesOf(IEnumerable<(DateOnly Day, TransactionLeg Leg)> entries, IReadOnlyDictionary<Guid, Asset> assets) =>
        entries.Where(e => assets.GetValueOrDefault(e.Leg.AssetId) is { Class: AssetClass.Crypto or AssetClass.Stablecoin }).GroupBy(e => assets[e.Leg.AssetId].Symbol.ToUpperInvariant())
            .ToDictionary(g => g.Key, g => (g.Min(e => e.Day).AddDays(-PriceDays), g.Max(e => e.Day)), StringComparer.OrdinalIgnoreCase);

    /// <param name="coinPrice">Euro-Kurs eines Coins am Ende eines Tages oder <c>null</c>.</param>
    public static CashFlowView? Build(CashFlowInput input, Func<string, DateOnly, decimal?> coinPrice)
    {
        var found = new List<(DateOnly Day, Bucket Bucket, decimal Eur)>();
        var days = new List<DateOnly>();
        var without = 0;
        foreach (var (day, bucket, leg, sign) in Entries(input.Transactions))
        {
            days.Add(day);
            if (PriceOf(input.Assets.GetValueOrDefault(leg.AssetId), day, coinPrice) is { } price) found.Add((day, bucket, sign * leg.Amount * price));
            else without++;
        }

        var moves = input.Moves.Where(m => input.Banks.Contains(m.Move.AccountId)).ToList();
        without += moves.Count(m => m.Move.Currency != "EUR");
        without += input.Transactions.Count(t => t.Status != TransactionStatus.Ignored && t.Type is TransactionType.Deposit or TransactionType.Withdrawal
            && t.Legs.Any(l => !l.IsFee && input.Assets.GetValueOrDefault(l.AssetId) is { Class: AssetClass.Fiat, Symbol: not "EUR" }));
        foreach (var s in Sides(input))
        {
            days.Add(s.Day);
            if (!s.Own) found.Add((s.Day, (s.Bank, s.Amount > 0) switch { (true, true) => Bucket.Income, (true, false) => Bucket.Spending, (false, true) => Bucket.PaidIn, _ => Bucket.PaidOut }, Math.Abs(s.Amount)));
        }

        foreach (var c in input.Cards)
        {
            days.Add(BerlinTime.DateOf(c.AtUtc));
            found.Add((days[^1], Bucket.Spending, -c.Amount));
        }

        days.AddRange(moves.Where(m => m.Move.Currency != "EUR").Select(m => m.Move.Day));
        days.RemoveAll(d => d > input.Today);
        if (days.Count == 0) return null;
        var sums = found.ToLookup(f => (First(f.Day), f.Bucket), f => f.Eur);
        var months = new List<CashFlowMonth>();
        for (var month = First(days.Min()); month <= input.Today; month = month.AddMonths(1))
        {
            decimal Of(Bucket bucket) => sums[(month, bucket)].Sum();
            months.Add(new(month)
            {
                Income = Of(Bucket.Income), Spending = Of(Bucket.Spending), Dividends = Of(Bucket.Dividends), Interest = Of(Bucket.Interest), Rewards = Of(Bucket.Rewards),
                Fees = Of(Bucket.Fees), Taxes = Of(Bucket.Taxes), PaidIn = Of(Bucket.PaidIn), PaidOut = Of(Bucket.PaidOut),
            });
        }

        return new(months, moves.Count > 0 ? moves.Min(m => m.Move.Day) : null, input.Cards.Count > 0, without);
    }

    /// <summary>Gebühren, Funding und einbehaltene Steuern je Konto. Ohne Kurs fehlen sie, statt als 0 zu zählen.</summary>
    public static IReadOnlyList<AccountCost> Costs(CashFlowInput input, Func<string, DateOnly, decimal?> coinPrice) =>
        [.. CostEntries(input.Transactions).Select(e => (e, Price: PriceOf(input.Assets.GetValueOrDefault(e.Leg.AssetId), e.Day, coinPrice))).Where(x => x.Price is not null).Select(x => new AccountCost(x.e.Account, x.e.Day, x.e.Kind, x.e.Sign * x.e.Leg.Amount * x.Price!.Value))];

    /// <summary>Coins, deren Tageskurs <see cref="Costs"/> ab einem Tag braucht.</summary>
    public static IReadOnlyDictionary<string, (DateOnly From, DateOnly To)> CostNeeds(IReadOnlyList<Transaction> transactions, IReadOnlyDictionary<Guid, Asset> assets, DateOnly since) =>
        RangesOf(CostEntries(transactions).Where(e => e.Day >= since).Select(e => (e.Day, e.Leg)), assets);

    private static IEnumerable<(Guid Account, DateOnly Day, CostKind Kind, TransactionLeg Leg, int Sign)> CostEntries(IReadOnlyList<Transaction> transactions)
    {
        foreach (var t in transactions.Where(t => t.Status != TransactionStatus.Ignored))
        {
            CostKind? kind = t.Type switch { TransactionType.Fee => CostKind.Fee, TransactionType.FundingFee => CostKind.Funding, TransactionType.Tax => CostKind.Tax, _ => null };
            var day = BerlinTime.DateOf(t.TimestampUtc);
            foreach (var leg in t.Legs)
                if (leg.IsFee) yield return (t.AccountId, day, CostKind.Fee, leg, 1);
                else if (kind is { } k) yield return (t.AccountId, day, k, leg, leg.Direction == LegDirection.Out ? 1 : -1);
        }
    }

    /// <summary>Bankumsätze, die nur zwischen eigenen Konten wandern, je Konto und Kennung.</summary>
    public static IReadOnlyDictionary<(Guid Account, string Key), OwnMove> OwnMoves(CashFlowInput input) =>
        Sides(input).Where(s => s is { Bank: true, Own: true, Key: not null, Found: not null }).DistinctBy(s => (s.Account, s.Key)).ToDictionary(s => (s.Account, s.Key!), s => s.Found!);

    /// <summary>Alle Bewegungen in Euro auf Bankkonten, Depots und Börsen; eigene Überweisungen sind markiert.</summary>
    private static List<Side> Sides(CashFlowInput input)
    {
        var own = new Dictionary<string, Guid>(StringComparer.Ordinal);
        foreach (var (iban, account) in input.Moves.Select(m => (m.Details.OwnIban, m.Move.AccountId)).Concat(input.OwnIbans.Select(o => ((string?)o.Key, o.Value))))
            if (Plain(iban) is { } plain) own.TryAdd(plain, account);
        var sides = input.Moves.Where(m => input.Banks.Contains(m.Move.AccountId) && m.Move.Currency == "EUR").Select(m => (Iban: Plain(m.Details.Iban), m.Move, m.Key, m.Details))
            .Select(m =>
            {
                Guid? other = m.Iban is not null && own.TryGetValue(m.Iban, out var account) ? account : null;
                var (hint, everyday) = Categorizer.HintsOf(m.Details, input.Names);
                return new Side(m.Move.AccountId, m.Move.Day, m.Move.Amount, true, m.Iban is not null, m.Key)
                {
                    Hint = hint, Everyday = everyday, Own = other is not null, Found = other is null ? null : new(other == m.Move.AccountId ? null : other, null, OwnMoveBasis.Iban, false),
                };
            })
            .Concat(input.Transactions.Where(t => t.Status != TransactionStatus.Ignored && t.Type is TransactionType.Deposit or TransactionType.Withdrawal)
                .SelectMany(t => t.Legs.Where(l => !l.IsFee && input.Assets.GetValueOrDefault(l.AssetId) is { Class: AssetClass.Fiat, Symbol: "EUR" })
                    .Select(l => new Side(t.AccountId, BerlinTime.DateOf(t.TimestampUtc), l.Direction == LegDirection.In ? l.Amount : -l.Amount, false, false) { AtUtc = t.TimestampUtc }))).ToList();
        MarkTransfers(sides);
        return sides;
    }

    private static DateOnly First(DateOnly day) => new(day.Year, day.Month, 1);

    private static string? Plain(string? iban) => iban is null || string.IsNullOrWhiteSpace(iban) ? null : string.Concat(iban.Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();

    /// <summary>Erträge und Kosten mit Vorzeichen: Eine Erstattung mindert Steuern, ein weitergegebenes Geschenk die Boni.</summary>
    private static IEnumerable<(DateOnly Day, Bucket Bucket, TransactionLeg Leg, int Sign)> Entries(IReadOnlyList<Transaction> transactions)
    {
        foreach (var t in transactions.Where(t => t.Status != TransactionStatus.Ignored))
        {
            Bucket? bucket = t.Type switch
            {
                TransactionType.Dividend => Bucket.Dividends,
                TransactionType.Interest or TransactionType.Lending => Bucket.Interest,
                TransactionType.Staking or TransactionType.Airdrop or TransactionType.Mining or TransactionType.Bonus or TransactionType.GiftIn or TransactionType.GiftOut => Bucket.Rewards,
                TransactionType.Fee => Bucket.Fees,
                TransactionType.Tax => Bucket.Taxes,
                TransactionType.Spend => Bucket.Spending,
                _ => null,
            };
            var day = BerlinTime.DateOf(t.TimestampUtc);
            var cost = bucket is Bucket.Fees or Bucket.Taxes or Bucket.Spending;
            foreach (var leg in t.Legs)
                if (leg.IsFee) yield return (day, Bucket.Fees, leg, 1);
                else if (bucket is { } b) yield return (day, b, leg, cost == (leg.Direction == LegDirection.Out) ? 1 : -1);
        }
    }

    private static decimal? PriceOf(Asset? asset, DateOnly day, Func<string, DateOnly, decimal?> coinPrice)
    {
        if (asset is { Class: AssetClass.Fiat, Symbol: "EUR" }) return 1m;
        if (asset is not { Class: AssetClass.Crypto or AssetClass.Stablecoin }) return null;
        for (var back = 0; back <= PriceDays; back++)
            if (coinPrice(asset.Symbol.ToUpperInvariant(), day.AddDays(-back)) is { } price) return price;
        return null;
    }

    /// <summary>
    /// Abgang und Eingang mit demselben Betrag auf zwei eigenen Konten kurz nacheinander sind eine Überweisung. Zwischen zwei Bankkonten nur, wenn mindestens eine Bank das Gegenkonto nicht nennt.
    /// Eine Einzahlung vom Bankkonto auf ein Depot bleibt dort eine Einzahlung, nur die Ausgabe der Bank entfällt.
    /// Jede Buchung gehört zu höchstens einer Überweisung. Passen mehrere, gewinnt der stärkste Beleg: Gegenkonto, dann ein Hinweis aufs Sparen, dann der kürzeste Abstand.
    /// </summary>
    private static void MarkTransfers(List<Side> sides)
    {
        var incoming = sides.Where(s => s.Amount > 0).ToLookup(s => s.Amount);
        var pairs = sides.Where(s => s.Amount < 0).SelectMany(o => incoming[-o.Amount].Where(i => Fits(o, i)).Select(i => (Out: o, In: i, Days: BankDays(o.Day, i.Day))))
            .OrderByDescending(p => (p.Out.Own ? 1 : 0) + (p.In.Own ? 1 : 0)).ThenByDescending(p => p.Out.Hint || p.In.Hint).ThenBy(p => Math.Abs(p.In.Day.DayNumber - p.Out.Day.DayNumber)).ThenBy(p => p.Days < 0)
            .ThenBy(p => p.Out.AtUtc is { } sent && p.In.AtUtc is { } arrived ? (arrived - sent).Duration() : TimeSpan.Zero).ThenBy(p => p.Out.Day).ThenBy(p => p.Out.Key, StringComparer.Ordinal).ThenBy(p => p.In.Key, StringComparer.Ordinal);
        foreach (var (o, i, _) in pairs)
        {
            if (o.Paired || i.Paired) continue;
            o.Paired = i.Paired = true;
            var basis = o.Own || i.Own ? OwnMoveBasis.Iban : o.Day == i.Day ? OwnMoveBasis.SameDay : OwnMoveBasis.Later;
            var (brokers, likely) = (!o.Bank && !i.Bank, basis == OwnMoveBasis.Later && !o.Hint && !i.Hint);
            (o.Own, o.Found) = (o.Bank || brokers, new(i.Account, i.Day, basis, likely));
            (i.Own, i.Found) = (i.Bank || brokers, new(o.Account, o.Day, basis, likely));
        }
    }

    private static bool Fits(Side o, Side i) => o.Account != i.Account && BankDays(o.Day, i.Day) is >= -EarlyDays and <= TransferDays
        && (o.Own || i.Own ? MayBe(o, i) && MayBe(i, o) : !o.Everyday && !i.Everyday && !(i.Bank && o.Bank && i.Partner && o.Partner));

    /// <summary>Nennt eine Seite ihr Gegenkonto, kommt nur dieses in Frage.</summary>
    private static bool MayBe(Side side, Side other) => side.Own ? side.Found!.Other is not { } account || account == other.Account : !(side.Partner && other.Bank);

    /// <summary>Banktage von <paramref name="from"/> bis <paramref name="to"/>, ohne Wochenenden; negativ, wenn <paramref name="to"/> früher liegt.</summary>
    private static int BankDays(DateOnly from, DateOnly to)
    {
        if (to < from) return -BankDays(to, from);
        // Weit Auseinanderliegendes braucht keine genaue Zahl.
        if (to.DayNumber - from.DayNumber > 10) return int.MaxValue;
        var days = 0;
        for (var d = from.AddDays(1); d <= to; d = d.AddDays(1))
            if (d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)) days++;
        return days;
    }
}
