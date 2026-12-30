using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Securities;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Application.Securities;

/// <summary>Was in der Rohzeile eines Brokers über das Papier steht, die Buchung selbst aber nicht nennt.</summary>
/// <param name="Shares">Mit Vorzeichen: negativ heißt ausgebucht.</param>
public sealed record SecurityRow(Guid RecordId, string? Isin, string? Name, AssetClass? Class, decimal? Shares, string Event);

/// <summary>Port: liest die Rohzeilen eines Brokers noch einmal, ohne neuen Import.</summary>
public interface ISecurityRowReader
{
    string Source { get; }
    SecurityRow? Read(RawRecord record);
}

/// <param name="Key">ISIN, sonst die Kennung des Papiers in der Datenbank.</param>
/// <param name="Kind">Steuerliche Art, mit der gerechnet wird.</param>
/// <param name="KindSource">Woher die Art stammt: <c>Stated</c> angegeben, <c>Named</c> am Namen oder an der Meldung des Brokers erkannt, <c>Unknown</c> offen (gerechnet wird dann ohne Teilfreistellung).</param>
public sealed record SecurityPaper(Guid Id, string Key, string? Isin, string Name, AssetClass Class, SecurityKind Kind, KindSource KindSource);

public enum KindSource { Stated, Named, Unknown }

public enum SecurityQuestionType { Kind, Action, Booking, Purchase, FundPrice, OldFund }

/// <summary>Offener Punkt mit allem, was für die Antwort nötig ist.</summary>
/// <param name="Options">Mögliche Antworten bei Kapitalmaßnahmen, die wahrscheinlichste zuerst.</param>
public sealed record SecurityQuestion(SecurityQuestionType Type, Guid? AccountId, Guid? AssetId, Guid? TransactionId, DateOnly? On, int? Year, decimal? Quantity, decimal? AmountEur, string? Event)
{
    public IReadOnlyList<SecurityAction> Options { get; init; } = [];
}

/// <summary>Kapitalmaßnahme, die gerechnet wurde, zum Nachlesen und Ändern.</summary>
/// <param name="Trade">Kauf oder Verkauf, den der Nutzer bestätigt oder um den Betrag ergänzt hat.</param>
public sealed record SettledAction(Guid TransactionId, Guid AccountId, Guid AssetId, DateOnly On, decimal? Quantity, string Event, SecurityAction Action, decimal? AmountEur, bool Stated, bool Trade = false);

public sealed record SecurityLedgerResult(
    IReadOnlyList<SecurityBooking> Bookings, IReadOnlyDictionary<Guid, SecurityPaper> Papers, IReadOnlyList<SecurityQuestion> Questions, IReadOnlyList<SettledAction> Actions);

/// <summary>Macht aus gespeicherten Buchungen, Rohzeilen und eigenen Angaben die Buchungen für die Rechnung. Was sich nicht sicher deuten lässt, wird gefragt und nie geraten.</summary>
public static partial class SecurityLedger
{
    /// <summary>Ausübung und Auszahlung eines Scheins stehen im Export oft an verschiedenen Tagen.</summary>
    private static readonly TimeSpan SameEvent = TimeSpan.FromDays(14);

    private sealed record Move(Transaction Booking, SecurityPaper Paper, decimal? Shares, decimal? Cash, string Event)
    {
        public DateOnly On => BerlinTime.DateOf(Booking.TimestampUtc);
        public bool Cancels => Event.Contains("CANCEL", StringComparison.OrdinalIgnoreCase);
    }

    public static SecurityLedgerResult Build(
        IEnumerable<Transaction> transactions, IReadOnlyDictionary<Guid, Asset> assets, IReadOnlyDictionary<Guid, SecurityRow> rows, SecurityDecisions decisions)
    {
        var papers = new Dictionary<Guid, SecurityPaper>();
        var byIsin = assets.Values.Where(a => IsSecurity(a.Class) && a.Isin is not null).GroupBy(a => a.Isin!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.OrderBy(a => a.Id).First(), StringComparer.OrdinalIgnoreCase);
        var bookings = new List<SecurityBooking>();
        var questions = new List<SecurityQuestion>();
        var settled = new List<SettledAction>();
        var moves = new List<Move>();

        SecurityPaper Paper(Guid id, string? isin, string name, AssetClass cls)
        {
            if (papers.TryGetValue(id, out var known)) return known;
            var paper = new SecurityPaper(id, isin ?? id.ToString("N"), isin, name, cls, SecurityKind.Note, KindSource.Unknown);
            var (kind, source) = decisions[SecurityDecisions.KindOf(paper)]?.Kind is { } stated ? (stated, KindSource.Stated) : KindByName(cls, name);
            return papers[id] = paper with { Kind = kind, KindSource = source };
        }

        SecurityPaper OfAsset(Asset a) => Paper(a.Id, a.Isin, a.Name ?? a.Symbol, a.Class);
        SecurityPaper? OfRow(SecurityRow? r) => r?.Isin is not { Length: > 0 } isin ? null
            : byIsin.TryGetValue(isin, out var a) ? OfAsset(a)
            // Ein Papier, das nie gekauft wurde, etwa eine Dividende aus der Zeit vor dem Export.
            : Paper(new Guid(MD5.HashData(Encoding.UTF8.GetBytes("isin:" + isin.ToUpperInvariant()))), isin, r.Name ?? isin, r.Class ?? AssetClass.Stock);
        bool IsEur(TransactionLeg l) => assets.GetValueOrDefault(l.AssetId) is { Class: AssetClass.Fiat } f && f.Symbol.Equals("EUR", StringComparison.OrdinalIgnoreCase);

        foreach (var t in transactions.Where(t => t.Status != TransactionStatus.Ignored).OrderBy(t => t.TimestampUtc).ThenBy(t => t.Id))
        {
            if (t.Legs.Any(l => assets.GetValueOrDefault(l.AssetId)?.Class is AssetClass.Crypto or AssetClass.Stablecoin)) continue;
            var row = t.RawRecordIds.Select(id => rows.GetValueOrDefault(id)).FirstOrDefault(r => r is not null);
            var leg = t.Legs.FirstOrDefault(l => assets.GetValueOrDefault(l.AssetId) is { } a && IsSecurity(a.Class));
            var cash = t.Legs.Where(l => IsEur(l) && !l.IsFee).Sum(l => l.Direction == LegDirection.In ? l.Amount : -l.Amount);
            var fee = t.Legs.Where(l => IsEur(l) && l.IsFee).Sum(l => l.Amount);
            var day = BerlinTime.DateOf(t.TimestampUtc);

            switch (t.Type)
            {
                case TransactionType.Buy or TransactionType.Sell or TransactionType.Trade when leg is not null:
                    var traded = OfAsset(assets[leg.AssetId]);
                    var buy = leg.Direction == LegDirection.In;
                    var plain = cash != 0m && buy == cash < 0m && t.Legs.All(l => IsEur(l) || l == leg);
                    var checkedTrade = decisions[SecurityDecisions.ActionOf(t.Id)];
                    // Ohne Eurobetrag, etwa bei einem Handel in fremder Währung, gilt der angegebene; Gebühren sind darin schon enthalten.
                    var amount = plain ? Math.Abs(cash) : checkedTrade?.AmountEur;
                    if (checkedTrade is null ? !plain || t.Status == TransactionStatus.NeedsReview : amount is null)
                        questions.Add(new(SecurityQuestionType.Booking, t.AccountId, traded.Id, t.Id, day, null, buy ? leg.Amount : -leg.Amount, plain ? Math.Abs(cash) : null, t.Note) { Options = [SecurityAction.NoEffect] });
                    else if (checkedTrade is not null)
                        settled.Add(new(t.Id, t.AccountId, traded.Id, day, buy ? leg.Amount : -leg.Amount, t.Note ?? "", SecurityAction.NoEffect, amount, Stated: true, Trade: true));
                    if (amount is { } eur)
                        bookings.Add(new(t.Id, t.AccountId, t.TimestampUtc, buy ? SecurityMove.Buy : SecurityMove.Sell) { AssetId = traded.Id, Quantity = leg.Amount, AmountEur = eur, FeeEur = plain ? fee : 0m });
                    break;

                case TransactionType.Dividend when cash > 0m:
                    bookings.Add(new(t.Id, t.AccountId, t.TimestampUtc, SecurityMove.Distribution) { AssetId = OfRow(row)?.Id, AmountEur = cash });
                    break;

                case TransactionType.Interest when cash > 0m:
                    bookings.Add(new(t.Id, t.AccountId, t.TimestampUtc, SecurityMove.Interest) { AmountEur = cash });
                    break;

                case TransactionType.Tax when cash != 0m:
                    if (t.Status == TransactionStatus.NeedsReview && decisions[SecurityDecisions.ActionOf(t.Id)] is null)
                        questions.Add(new(SecurityQuestionType.Booking, t.AccountId, OfRow(row)?.Id, t.Id, day, null, null, Math.Abs(cash), t.Note) { Options = [SecurityAction.NoEffect] });
                    else
                        bookings.Add(new(t.Id, t.AccountId, t.TimestampUtc, cash < 0m ? SecurityMove.TaxWithheld : SecurityMove.TaxRefunded) { AmountEur = Math.Abs(cash) });
                    break;

                case var _ when leg is not null:
                    moves.Add(new(t, OfAsset(assets[leg.AssetId]), leg.Direction == LegDirection.In ? leg.Amount : -leg.Amount, cash == 0m ? null : cash, row?.Event ?? t.Note ?? ""));
                    break;

                case TransactionType.Unknown when t.Status == TransactionStatus.NeedsReview && OfRow(row) is { } touched && row!.Class is null or AssetClass.Stock or AssetClass.Etf or AssetClass.Etn or AssetClass.Derivative:
                    moves.Add(new(t, touched, row.Shares, cash == 0m ? null : cash, row.Event));
                    break;
            }
        }

        Settle(moves);
        // Angegebene Käufe, die in keiner Datei stehen.
        foreach (var (account, asset) in bookings.Where(b => b.AssetId is not null).Select(b => (b.AccountId, b.AssetId!.Value)).Distinct().ToList())
            foreach (var (p, i) in (decisions[SecurityDecisions.PurchaseOf(account, papers[asset])]?.Purchases ?? []).Select((p, i) => (p, i)))
                bookings.Add(new(new Guid(MD5.HashData(Encoding.UTF8.GetBytes($"purchase:{account:N}:{asset:N}:{i}"))), account, BerlinTime.ToUtc(p.On, TimeOnly.MinValue), SecurityMove.Buy)
                    { AssetId = asset, Quantity = p.Quantity, AmountEur = p.CostEur });

        foreach (var paper in papers.Values.Where(x => x.KindSource == KindSource.Unknown))
            questions.Add(new(SecurityQuestionType.Kind, null, paper.Id, null, null, null, null, null, null));
        return new(bookings, papers, questions, settled);

        void Settle(List<Move> open)
        {
            var done = new HashSet<Guid>();
            void Done(Move m, SecurityAction action, decimal? amount, bool stated)
            {
                done.Add(m.Booking.Id);
                settled.Add(new(m.Booking.Id, m.Booking.AccountId, m.Paper.Id, m.On, m.Shares, m.Event, action, amount, stated));
            }

            foreach (var m in open)
                if (decisions[SecurityDecisions.ActionOf(m.Booking.Id)] is { Action: { } action } v && Apply(m, action, v)) Done(m, action, v.AmountEur ?? m.Cash, stated: true);

            // Eine Rücknahme hebt die letzte gleich große Einbuchung desselben Papiers auf.
            foreach (var cancel in open.Where(m => m.Cancels && m.Shares is not null))
                if (!done.Contains(cancel.Booking.Id) && open.LastOrDefault(m => !m.Cancels && !done.Contains(m.Booking.Id) && Same(m, cancel) && m.Shares == -cancel.Shares && m.Booking.TimestampUtc <= cancel.Booking.TimestampUtc) is { } first)
                {
                    Done(first, SecurityAction.NoEffect, null, stated: false);
                    Done(cancel, SecurityAction.NoEffect, null, stated: false);
                }

            // Ausübung bucht die Stücke aus, die Auszahlung steht in einer eigenen Zeile.
            foreach (var gone in open.Where(m => m is { Shares: < 0m, Cash: null, Paper.Kind: SecurityKind.Derivative }))
                if (!done.Contains(gone.Booking.Id) && open.Where(m => m is { Shares: null, Cash: > 0m } && !done.Contains(m.Booking.Id) && Same(m, gone) && (m.Booking.TimestampUtc - gone.Booking.TimestampUtc).Duration() <= SameEvent)
                        .MinBy(m => (m.Booking.TimestampUtc - gone.Booking.TimestampUtc).Duration()) is { } paid)
                {
                    bookings.Add(new(gone.Booking.Id, gone.Booking.AccountId, gone.Booking.TimestampUtc, SecurityMove.Sell) { AssetId = gone.Paper.Id, Quantity = -gone.Shares!.Value, AmountEur = paid.Cash!.Value });
                    Done(gone, SecurityAction.Redemption, paid.Cash, stated: false);
                    Done(paid, SecurityAction.NoEffect, paid.Cash, stated: false);
                }

            foreach (var m in open.Where(m => !done.Contains(m.Booking.Id)))
                questions.Add(new(SecurityQuestionType.Action, m.Booking.AccountId, m.Paper.Id, m.Booking.Id, m.On, null, m.Shares, m.Cash, m.Event) { Options = OptionsOf(m) });
        }

        static bool Same(Move a, Move b) => a.Booking.AccountId == b.Booking.AccountId && a.Paper.Id == b.Paper.Id;

        bool Apply(Move m, SecurityAction action, SecurityValue v)
        {
            var quantity = Math.Abs(m.Shares ?? v.Quantity ?? 0m);
            var b = new SecurityBooking(m.Booking.Id, m.Booking.AccountId, m.Booking.TimestampUtc, SecurityMove.Buy) { AssetId = m.Paper.Id, Quantity = quantity };
            var amount = v.AmountEur ?? m.Cash;
            switch (action)
            {
                case SecurityAction.NoEffect: return true;
                case SecurityAction.Income when amount is > 0m:
                    bookings.Add(b with { Move = SecurityMove.Distribution, Quantity = 0m, AmountEur = amount.Value });
                    if (m.Shares > 0m) bookings.Add(b with { AmountEur = amount.Value });
                    return true;
                case var _ when quantity == 0m: return false;
                case SecurityAction.Split: bookings.Add(b with { Move = SecurityMove.Split }); return true;
                case SecurityAction.Allotment when v.AmountEur is >= 0m: bookings.Add(b with { AmountEur = v.AmountEur.Value }); return true;
                case SecurityAction.Exchange when v.OtherAssetId is { } other && v.Quantity is > 0m && papers.ContainsKey(other):
                    bookings.Add(b with { Move = SecurityMove.Exchange, AssetId = other, Quantity = v.Quantity.Value, ToAssetId = m.Paper.Id, ToQuantity = quantity });
                    return true;
                case SecurityAction.FromOwnAccount when v.OtherAccountId is { } from:
                    bookings.Add(b with { Move = SecurityMove.Exchange, AccountId = from, ToAccountId = m.Booking.AccountId, ToQuantity = quantity });
                    return true;
                case SecurityAction.Redemption when amount is >= 0m: bookings.Add(b with { Move = SecurityMove.Sell, AmountEur = amount.Value }); return true;
                case SecurityAction.Worthless: bookings.Add(b with { Move = SecurityMove.Sell }); return true;
                case SecurityAction.GivenAway: bookings.Add(b with { Move = SecurityMove.Remove }); return true;
                default: return false;
            }
        }
    }

    private static IReadOnlyList<SecurityAction> OptionsOf(Move m) => m switch
    {
        { Shares: > 0m } when m.Event.Contains("SPLIT", StringComparison.OrdinalIgnoreCase) =>
            [SecurityAction.Split, SecurityAction.Exchange, SecurityAction.Allotment, SecurityAction.Income, SecurityAction.FromOwnAccount, SecurityAction.NoEffect],
        { Shares: > 0m } => [SecurityAction.Allotment, SecurityAction.Exchange, SecurityAction.Split, SecurityAction.Income, SecurityAction.FromOwnAccount, SecurityAction.NoEffect],
        { Shares: < 0m } => [SecurityAction.Worthless, SecurityAction.Redemption, SecurityAction.NoEffect, SecurityAction.GivenAway],
        _ => [SecurityAction.Redemption, SecurityAction.Income, SecurityAction.NoEffect],
    };

    public static bool IsSecurity(AssetClass c) => c is AssetClass.Stock or AssetClass.Etf or AssetClass.Etn or AssetClass.Derivative;

    /// <summary>Nur eindeutige Fälle. Bei Fonds entscheidet die Aktienquote über die Teilfreistellung, bei ETC der Anspruch auf Lieferung; beides steht nicht im Namen.</summary>
    public static (SecurityKind Kind, KindSource Source) KindByName(AssetClass cls, string name) => cls switch
    {
        AssetClass.Stock => (SecurityKind.Stock, KindSource.Named),
        // Broker führen Gold-Papiere mal als Derivat, mal als Fonds. Mit Anspruch auf Lieferung gelten sie als privater Verkauf, das muss der Nutzer sagen.
        AssetClass.Derivative or AssetClass.Etf when IsMetal(name) => (cls == AssetClass.Derivative ? SecurityKind.Derivative : SecurityKind.Note, KindSource.Unknown),
        AssetClass.Derivative => (SecurityKind.Derivative, KindSource.Named),
        AssetClass.Etf when Interest().IsMatch(name) => (SecurityKind.OtherFund, KindSource.Named),
        AssetClass.Etf when !Mixed().IsMatch(name) && FundIndexes.Of(name) is not null => (SecurityKind.EquityFund, KindSource.Named),
        AssetClass.Etf => (SecurityKind.OtherFund, KindSource.Unknown),
        _ => (SecurityKind.Note, KindSource.Unknown),
    };

    /// <summary>Ein Papier auf das Metall selbst, kein Minenfonds und kein Hebelprodukt.</summary>
    public static bool IsMetal(string name) => Metal().IsMatch(name) && !NotMetal().IsMatch(name);

    [GeneratedRegex(@"\b(xetra[- ]?gold|gold|silber|silver|platin|platinum|palladium)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Metal();

    [GeneratedRegex(@"\b(min(ers?|ing|en)|producers?|turbo|knock|call|put|long|short|open[- ]?end|optionsschein|faktor|factor|mini|bull|bear)\b|goldm|\d+x\b|\bx\d+", RegexOptions.IgnoreCase)]
    private static partial Regex NotMetal();

    [GeneratedRegex(@"\b(bonds?|anleihen?|overnight|geldmarkt|money market|treasur(y|ies)|govt|government|€str|estr|fed funds)\b|overnight", RegexOptions.IgnoreCase)]
    private static partial Regex Interest();

    [GeneratedRegex(@"\b(real estate|immobilien|reit|multi[- ]?asset|portfolio|lifestrategy|swap)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Mixed();
}
