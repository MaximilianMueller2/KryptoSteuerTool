using System.Globalization;
using KryptoSteuer.Application.Accounts;
using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Model;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Application.Tax;

/// <summary>Zählt eine Zeile der Spur in der Steuerberechnung mit?</summary>
public enum TrailState
{
    Counted,
    /// <summary>Zählt erst, wenn der offene Punkt dazu geklärt ist.</summary>
    Open,
    /// <summary>Umbuchung innerhalb der Plattform, ändert den Gesamtbestand nicht.</summary>
    Internal,
    /// <summary>Als geprüft bestätigt und deshalb ohne Wirkung.</summary>
    Reviewed,
}

/// <summary>Eine Bewegung des Coins. <paramref name="Known"/>: Bestand, mit dem die Berechnung danach arbeitet; <paramref name="AtSource"/>: Bestand laut Datei.</summary>
public sealed record TrailEntry(DateTimeOffset AtUtc, string What, decimal Change, decimal Known, decimal? AtSource, TrailState State);

public enum TrailClueKind
{
    /// <summary>Lag schon vor der ersten Zeile der Datei auf dem Konto.</summary>
    BeforeExport,
    /// <summary>Zugang, den die Bestandsspalte der Datei verrät.</summary>
    Inflow,
    /// <summary>Einzahlung, deren Absender in den Daten fehlt.</summary>
    Deposit,
    /// <summary>Buchung, die die App nicht deuten kann oder die nur bestätigt wurde.</summary>
    Booking,
    /// <summary>Abgang von einem anderen eigenen Konto ohne bekanntes Ziel.</summary>
    OtherAccountOut,
    /// <summary>Ein anderes Konto hielt zu dieser Zeit genug davon.</summary>
    OtherAccountHeld,
}

/// <summary>Mögliche Herkunft fehlender Coins. <paramref name="Fits"/>: Die Menge passt zur fehlenden.</summary>
public sealed record TrailClue(TrailClueKind Kind, DateTimeOffset AtUtc, decimal Quantity, string Text, bool Fits);

/// <summary>
/// Weg eines Coins auf einem Konto bis zu einem Abgang, für den Coins fehlen. <paramref name="SourceBefore"/> ist der Bestand laut Datei unmittelbar
/// vor dem Abgang; reicht er, waren die Coins sicher da und nur ihre Herkunft ist offen.
/// </summary>
public sealed record CoinTrail(
    string Symbol, string Account, string Platform, DateTimeOffset AtUtc, decimal Needed, decimal Known, decimal Missing, decimal? SourceBefore,
    IReadOnlyList<TrailClue> Clues, IReadOnlyList<TrailEntry> Entries);

/// <summary>Zeile einer Quelle, die den Bestand nach jeder Buchung nennt, in zeitlicher Reihenfolge.</summary>
public sealed record SourceRow(Guid RawRecordId, string Symbol, string Type, decimal Change, decimal? Balance);

/// <summary>Verfolgt einen Coin zurück: jede Bewegung, was davon mitzählt, und woher ein fehlender Rest stammen kann. Rechnet nichts um und ändert nichts.</summary>
public static class CoinTrailBuilder
{
    private const decimal Dust = 0.00000001m;
    private static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");

    /// <param name="rows">Zeilen der Quellen dieses Kontos, die einen Bestand nennen.</param>
    public static CoinTrail Build(
        Transaction outgoing, Guid assetId, TaxData data, TaxEngineResult result, IReadOnlyCollection<SourceRow> rows, IReadOnlyDictionary<Guid, Account> accounts)
    {
        var symbol = data.AssetsById[assetId].Symbol;
        string Name(Guid id) => accounts.GetValueOrDefault(id)?.Name ?? "?";
        var byRaw = rows.Where(r => r.Symbol.Equals(symbol, StringComparison.OrdinalIgnoreCase)).ToLookup(r => r.RawRecordId);
        var before = data.Transactions.Where(t => t.Id != outgoing.Id && Compare(t, outgoing) < 0).Order(Comparer<Transaction>.Create(Compare)).ToList();
        var unmatchedIn = Ids(FindingKind.UnmatchedTransferIn);
        var unmatchedOut = Ids(FindingKind.UnmatchedTransferOut);
        HashSet<Guid> Ids(FindingKind kind) => [.. result.Findings.Where(f => f.Kind == kind && f.TransactionId is not null).Select(f => f.TransactionId!.Value)];

        var entries = new List<TrailEntry>();
        var clues = new List<TrailClue>();
        var known = 0m;
        decimal? atSource = null;
        void Entry(DateTimeOffset at, string what, decimal change, TrailState state, decimal? balance)
        {
            if (state == TrailState.Counted) known += change;
            entries.Add(new TrailEntry(at, what, change, known, balance, state));
        }

        var openings = new Queue<OpeningBalance>(data.Openings
            .Where(o => o.AccountId == outgoing.AccountId && o.AssetId == assetId && o.HeldAtUtc <= outgoing.TimestampUtc && o.Origin is not (OpeningOrigin.Unexplained or OpeningOrigin.ReviewedBooking)).OrderBy(o => o.HeldAtUtc));
        void Openings(DateTimeOffset until)
        {
            while (openings.TryPeek(out var o) && o.HeldAtUtc <= until)
            {
                openings.Dequeue();
                if (o.Quantity < 0)
                {
                    Entry(o.HeldAtUtc, OriginLabel(o.Origin), o.Quantity, TrailState.Counted, null);
                    continue;
                }

                Entry(o.HeldAtUtc, OriginLabel(o.Origin), o.Quantity, o.Purchase is null ? TrailState.Open : TrailState.Counted, null);
                if (o.Purchase is null) clues.Add(new TrailClue(o.Origin == OpeningOrigin.BeforeExport ? TrailClueKind.BeforeExport : TrailClueKind.Inflow, o.HeldAtUtc, o.Quantity, OriginText(o, symbol), false));
            }
        }

        // Auszahlungen anderer Konten, die laut Nutzer hierher gingen, ohne eigene Buchung auf diesem Konto.
        var sent = result.Transfers.Where(t => t.ToAccountId == outgoing.AccountId && t.AssetId == assetId && !data.TransactionsById.ContainsKey(t.InTransactionId))
            .ToDictionary(t => t.OutTransactionId);

        foreach (var t in before)
        {
            if (sent.TryGetValue(t.Id, out var transfer))
            {
                Openings(t.TimestampUtc);
                Entry(t.TimestampUtc, $"Übertrag von {Name(t.AccountId)}", transfer.InQuantity, TrailState.Counted, null);
            }

            if (t.AccountId != outgoing.AccountId) continue;
            var source = t.RawRecordIds.SelectMany(id => byRaw[id]).ToList();
            var legs = t.Legs.Where(l => l.AssetId == assetId).ToList();
            if (legs.Count == 0 && source.Count == 0) continue;
            Openings(t.TimestampUtc);

            var ignored = t.Status == TransactionStatus.Ignored;
            var change = ignored && legs.Count == 0 ? source.Sum(r => r.Change) : legs.Sum(l => l.Direction == LegDirection.In ? l.Amount : -l.Amount);
            if (source.LastOrDefault(r => r.Balance is not null) is { } last) atSource = last.Balance;
            var reviewed = t.Status == TransactionStatus.NeedsReview && data.EngineDecisions.Acknowledged.Contains(t.Id);
            // Mit einem Kaufpreis zählt auch eine nur bestätigte Buchung: als eigener Zugang oder in einem Zugang zum selben Zeitpunkt.
            var priced = reviewed && change > 0 ? data.Openings.FirstOrDefault(o => o.AccountId == t.AccountId && o.AssetId == assetId && o.HeldAtUtc == t.TimestampUtc) : null;
            var state = ignored ? TrailState.Internal
                : priced is { Origin: OpeningOrigin.ReviewedBooking, Purchase: not null } ? TrailState.Counted
                : reviewed ? TrailState.Reviewed
                : t.Status == TransactionStatus.NeedsReview || unmatchedIn.Contains(t.Id) || unmatchedOut.Contains(t.Id) ? TrailState.Open : TrailState.Counted;
            var type = source.Count > 0 ? source[0].Type : null;
            Entry(t.TimestampUtc, Label(t, type), change, state, source.Count > 0 ? atSource : null);

            if (change <= Dust) continue;
            var coins = $"{Number(change)} {symbol}";
            if (unmatchedIn.Contains(t.Id))
                clues.Add(new TrailClue(TrailClueKind.Deposit, t.TimestampUtc, change,
                    $"Am {Day(t.TimestampUtc)} wurden {coins} eingezahlt. Von welchem Konto, steht nicht in den Daten.", false));
            else if (state == TrailState.Open)
                clues.Add(new TrailClue(TrailClueKind.Booking, t.TimestampUtc, change, $"Am {Day(t.TimestampUtc)} kamen {coins} über eine Buchung{Quoted(type)}, die die App nicht deuten kann.", false));
            else if (state == TrailState.Reviewed && (priced is null || priced.Origin == OpeningOrigin.ReviewedBooking))
                clues.Add(new TrailClue(TrailClueKind.Booking, t.TimestampUtc, change,
                    $"Am {Day(t.TimestampUtc)} kamen {coins} über eine Buchung{Quoted(type)}, die du als geprüft bestätigt hast. Einen Kaufpreis nennt sie nicht, deshalb zählt sie nicht mit.", false));
        }

        Openings(outgoing.TimestampUtc);

        var needed = outgoing.Legs.Where(l => l.AssetId == assetId && l.Direction == LegDirection.Out).Sum(l => l.Amount);
        var missing = Math.Max(0m, needed - known);
        var own = outgoing.RawRecordIds.SelectMany(id => byRaw[id]).ToList();
        var sourceBefore = own.FirstOrDefault(r => r.Balance is not null) is { } first ? first.Balance - first.Change : atSource;
        Entry(outgoing.TimestampUtc, Label(outgoing, own.FirstOrDefault()?.Type), -needed, TrailState.Open, own.LastOrDefault(r => r.Balance is not null)?.Balance);

        if (missing > Dust)
        {
            foreach (var t in before.Where(t => t.AccountId != outgoing.AccountId && unmatchedOut.Contains(t.Id)))
                if (t.Legs.FirstOrDefault(l => !l.IsFee && l.AssetId == assetId && l.Direction == LegDirection.Out) is { } leg)
                    clues.Add(new TrailClue(TrailClueKind.OtherAccountOut, t.TimestampUtc, leg.Amount,
                        $"Am {Day(t.TimestampUtc)} gingen {Number(leg.Amount)} {symbol} von {Name(t.AccountId)} ab. Wohin, ist noch offen.", false));

            var held = StockBook.Final(before, data.Openings.Where(o => o.HeldAtUtc <= outgoing.TimestampUtc), data.EngineDecisions.OwnAccountTransfers, a => a == assetId);
            foreach (var (key, quantity) in held.Where(h => h.Key.Account != outgoing.AccountId && h.Value + Dust >= missing))
                clues.Add(new TrailClue(TrailClueKind.OtherAccountHeld, outgoing.TimestampUtc, quantity,
                    $"Auf {Name(key.Account)} lagen zu dieser Zeit {Number(quantity)} {symbol}. Hast du davon etwas hierher geschickt?", false));
        }

        // Passende Mengen zuerst, dann was die Dateien selbst belegen, dann das Jüngste.
        var ranked = clues.Select(c => c with { Fits = missing > Dust && c.Kind != TrailClueKind.OtherAccountHeld && Math.Abs(c.Quantity - missing) <= missing * 0.01m })
            .OrderByDescending(c => c.Fits).ThenBy(c => c.Kind).ThenByDescending(c => c.AtUtc).ToList();
        var account = accounts.GetValueOrDefault(outgoing.AccountId);
        return new CoinTrail(symbol, Name(outgoing.AccountId), account?.Platform ?? "", outgoing.TimestampUtc, needed, known, missing, sourceBefore, ranked, entries);
    }

    /// <summary>Dieselbe Reihenfolge wie in der Steuerberechnung.</summary>
    private static int Compare(Transaction a, Transaction b)
    {
        var c = a.TimestampUtc.CompareTo(b.TimestampUtc);
        if (c == 0) c = string.CompareOrdinal(a.ExternalId ?? "", b.ExternalId ?? "");
        return c != 0 ? c : a.Id.CompareTo(b.Id);
    }

    private static string OriginText(OpeningBalance o, string symbol)
    {
        var coins = $"{Number(o.Quantity)} {symbol}";
        var day = Day(o.HeldAtUtc);
        return o.Origin switch
        {
            OpeningOrigin.MissingRows when o.AfterUtc is { } after && Day(after) != day =>
                $"Zwischen dem {Day(after)} und dem {day} stieg der Bestand laut Datei um {coins}. Eine Buchung dazu fehlt.",
            OpeningOrigin.MissingRows => $"Am {day} stieg der Bestand laut Datei um {coins}. Eine Buchung dazu fehlt.",
            OpeningOrigin.OtherArea => $"Am {day} kamen {coins} aus einem anderen Bereich der Plattform, z. B. Funding (P2P, Kartenkauf) oder Earn. Dieser Bereich hat einen eigenen Export.",
            OpeningOrigin.FuturesWallet => $"Im Futures-Bereich lagen am {day} {coins} mehr, als die Buchungen erklären. Ein älterer Export der Futures-Buchungen zeigt, woher sie kamen.",
            _ => $"{coins} lagen am {day} schon auf dem Konto. Der Kauf war davor und steht nicht in deinem Export.",
        };
    }

    private static string OriginLabel(OpeningOrigin origin) => origin switch
    {
        OpeningOrigin.BeforeExport => "Bestand vor dem Export",
        OpeningOrigin.OtherArea => "Zugang aus anderem Bereich",
        OpeningOrigin.FuturesWallet => "Guthaben im Futures-Bereich",
        OpeningOrigin.FuturesLost => "Im Futures-Bereich ohne Buchung verschwunden",
        _ => "Zugang ohne Buchung",
    };

    private static string Label(Transaction t, string? type) => t.Type switch
    {
        _ when t.Status == TransactionStatus.Ignored => "Umbuchung" + Quoted(type),
        TransactionType.Buy => "Kauf",
        TransactionType.Sell => "Verkauf",
        TransactionType.Trade => "Tausch",
        TransactionType.Deposit or TransactionType.TransferIn => "Einzahlung",
        TransactionType.Withdrawal or TransactionType.TransferOut => "Auszahlung",
        TransactionType.Airdrop => "Airdrop",
        TransactionType.Bonus => "Bonus",
        TransactionType.Staking or TransactionType.Lending or TransactionType.Interest => "Ertrag",
        TransactionType.Spend => "Bezahlt",
        TransactionType.Fee => "Gebühr",
        _ => "Buchung" + Quoted(type),
    };

    private static string Quoted(string? type) => string.IsNullOrWhiteSpace(type) ? "" : $" „{type}“";

    private static string Number(decimal value) => value.ToString("#,0.########", De);

    private static string Day(DateTimeOffset at) => BerlinTime.DateOf(at).ToString("dd.MM.yyyy", De);
}

/// <summary>Spur zu einem offenen Punkt der Prüfung, bei dem Coins fehlen.</summary>
public sealed class CoinTrailService(ITaxDataStore store, TaxRunService taxRuns, IEnumerable<IOpeningBalanceReader> readers, IAccountRepository accounts, TimeProvider clock)
{
    /// <summary><c>null</c>, wenn es die Buchung nicht gibt oder sie diesen Coin nicht abgibt.</summary>
    public async Task<CoinTrail?> GetAsync(Guid transactionId, Guid assetId, CancellationToken cancellationToken)
    {
        var data = await taxRuns.DataAsync(cancellationToken);
        if (!data.TransactionsById.TryGetValue(transactionId, out var outgoing) || !data.AssetsById.ContainsKey(assetId)
            || !outgoing.Legs.Any(l => l.AssetId == assetId && l.Direction == LegDirection.Out)) return null;
        var rows = new List<SourceRow>();
        foreach (var reader in readers)
            rows.AddRange(reader.Rows((await store.GetRawRecordsAsync(reader.Source, reader.ExternalIdPrefix, cancellationToken))
                .Where(r => r.AccountId == outgoing.AccountId).Select(r => r.Record)));
        var computed = await taxRuns.ComputeAsync(TaxRunRequest.Current(clock), cancellationToken);
        return CoinTrailBuilder.Build(outgoing, assetId, data, computed.Result, rows, (await accounts.ListAsync(cancellationToken)).ToDictionary(a => a.Id));
    }
}
