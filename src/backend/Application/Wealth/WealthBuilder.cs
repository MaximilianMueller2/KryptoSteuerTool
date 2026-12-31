using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Model;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Application.Wealth;

/// <summary>
/// Stellt alle Besitztümer zusammen: Krypto von den Börsen oder aus den Buchungen, Wertpapiere aus den Buchungen, dazu eigene Einträge.
/// Reine Funktion; fehlende Kurse bleiben offen und zählen nicht als 0.
/// </summary>
public static class WealthBuilder
{
    /// <summary>Kleinste Menge, die als Bestand gilt (Rundungsreste beim Verkauf).</summary>
    private const decimal Dust = 0.000001m;

    /// <summary>So weit dürfen Börse und Buchungen auseinanderliegen, damit der Kaufpreis laut Buchungen zur Menge passt.</summary>
    private const decimal QuantityTolerance = 0.01m;

    public static (IReadOnlyList<WealthGroup> Groups, IReadOnlyList<CashHint> CashHints) Build(WealthInput input)
    {
        var positions = new List<WealthPosition>();
        positions.AddRange(LivePositions(input));
        positions.AddRange(OpenFutures(input));
        positions.AddRange(LedgerCrypto(input));
        positions.AddRange(Securities(input));
        positions.AddRange(LivePapers(input));
        positions.AddRange(Estimated(input));
        // Nennt die Bank das Guthaben selbst, ersetzt es den von Hand eingetragenen Betrag desselben Kontos; beides zusammen zählte doppelt.
        positions.AddRange(input.Possessions.Where(p => p.Class != WealthClass.Cash || p.AccountId is not { } id || !(input.CashOnly.Contains(id) || input.Papers.ContainsKey(id)) || !input.Live.ContainsKey(id)).Select(p => Own(p, input)));

        var groups = positions.GroupBy(p => p.Class).OrderBy(g => g.Key).Select(g => new WealthGroup(
            g.Key, (g.Key == WealthClass.Debt ? -1 : 1) * g.Sum(p => p.ValueEur ?? 0m),
            g.OrderByDescending(p => p.ValueEur ?? -1m).ThenBy(p => p.Name, StringComparer.Ordinal).ToList(),
            g.Where(p => p.ValueEur is null).Select(p => p.Name).Distinct().ToList())).ToList();
        return (groups, CashHints(input));
    }

    /// <summary>Eigener Eintrag: Edelmetall nach Gewicht folgt dem Kurs, ein Kredit mit Rate seinem Plan, alles andere behält den eingetragenen Wert mit seinem Tag.</summary>
    private static WealthPosition Own(Possession p, WealthInput input)
    {
        var entered = new WealthPosition(p.Class, p.Name, null, p.AccountId, null, null, null, p.ValueEur, p.ValuedOn, null, WealthBasis.Manual, PossessionId: p.Id);
        if (p is { Metal: { } metal, Weight: { } weight, Unit: { } unit, Fineness: { } fineness } && p.FineGrams() is { } grams)
        {
            var price = input.Metals.GetValueOrDefault(metal);
            return entered with { Quantity = grams, PriceEur = price?.EurPerGram, ValueEur = grams * price?.EurPerGram, ValuedOn = price is null || price.Day >= input.Today ? null : price.Day, Metal = new(metal, weight, unit, fineness) };
        }

        if (p is { Class: WealthClass.Debt, LoanRate: { } rate, LoanPayment: { } payment })
        {
            var state = LoanPlan.At(p.ValueEur, p.ValuedOn, rate, payment, input.Today);
            return entered with { ValueEur = state.Remaining, ValuedOn = null, Loan = new(rate, payment, state.PaidOffOn, state.InterestLeft) };
        }

        return entered;
    }

    private static IEnumerable<WealthPosition> LivePositions(WealthInput input)
    {
        var bySymbol = input.Assets.Values.Where(a => a.Class is AssetClass.Crypto or AssetClass.Stablecoin)
            .GroupBy(a => a.Symbol, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        foreach (var account in input.Accounts)
        {
            if (!input.Live.TryGetValue(account.Id, out var balances)) continue;
            foreach (var (symbol, quantity) in balances)
            {
                var money = input.CashOnly.Contains(account.Id) || input.Papers.ContainsKey(account.Id);
                // Ein überzogenes Konto mindert das Vermögen. Bei Börsen sind kleine negative Reste nur Rundung.
                if (quantity == 0 || (quantity < 0 && !money)) continue;
                var cash = AssetCatalog.IsCurrency(symbol) || input.CashOnly.Contains(account.Id);
                var asset = bySymbol.GetValueOrDefault(symbol);
                var (price, day) = cash ? (input.LivePrice(symbol), null) : CoinPrice(input, symbol);
                yield return new WealthPosition(
                    cash ? WealthClass.Cash : WealthClass.Crypto, asset?.Name ?? symbol, symbol, account.Id, account.Name, quantity, price, price * quantity, day,
                    asset is null || cash ? null : CostOf(input, account.Id, asset.Id, quantity), WealthBasis.Exchange, AssetId: asset?.Id,
                    Coin: cash ? null : symbol.ToUpperInvariant(), CoinPerUnit: cash ? null : 1m);
            }
        }
    }

    /// <summary>Je Sparplan eine Zeile mit dem gezahlten Betrag; Stückzahl und Kurs kennt erst der Export.</summary>
    private static IEnumerable<WealthPosition> Estimated(WealthInput input) =>
        from e in input.Estimated.GroupBy(e => (e.AccountId, e.AssetId))
        let asset = input.Assets[e.Key.AssetId]
        let paid = e.Sum(b => b.Amount)
        select new WealthPosition(IsSecurity(asset.Class) ? WealthClass.Securities : WealthClass.Crypto, asset.Name ?? asset.Symbol, asset.Isin ?? asset.Symbol, e.Key.AccountId,
            input.Accounts.FirstOrDefault(a => a.Id == e.Key.AccountId)?.Name, null, null, paid, e.Max(b => b.Day), paid, WealthBasis.Estimated, AssetId: asset.Id);

    /// <summary>Was offene Futures gerade wert sind; ein Verlust mindert das Vermögen, auch wenn die Börse ihn noch nicht gebucht hat.</summary>
    private static IEnumerable<WealthPosition> OpenFutures(WealthInput input) =>
        from account in input.Accounts
        from result in input.OpenResults.GetValueOrDefault(account.Id) ?? new Dictionary<string, decimal>()
        where result.Value != 0
        let known = CoinPrice(input, result.Key)
        select new WealthPosition(WealthClass.Crypto, "Offene Futures", null, account.Id, account.Name, result.Value, known.Price, known.Price * result.Value, known.Day, null,
            WealthBasis.OpenFutures, Coin: result.Key.ToUpperInvariant(), CoinPerUnit: 1m);

    /// <summary>So lange nach der letzten Futures-Buchung gilt ein Konto als eines, auf dem noch etwas offen sein kann.</summary>
    private const int FuturesDays = 90;

    /// <summary>Offene Futures je Konto. Kennt die App sie nicht, obwohl dort zuletzt mit Futures gehandelt wurde, steht das Konto ohne Positionen da.</summary>
    public static IReadOnlyList<FuturesAccount> Futures(WealthInput input)
    {
        var last = input.Ledger.Futures.GroupBy(f => f.AccountId).ToDictionary(g => g.Key, g => BerlinTime.DateOf(g.Max(f => f.TimestampUtc)));
        var found = new List<FuturesAccount>();
        foreach (var account in input.Accounts)
        {
            if (input.Positions.TryGetValue(account.Id, out var positions))
            {
                if (positions.Count > 0) found.Add(new(account.Id, account.Name, true, [.. positions.Select(Valued).OrderByDescending(p => p.MarginEur ?? 0m).ThenBy(p => p.Market, StringComparer.Ordinal)]));
                continue;
            }

            if ((last.TryGetValue(account.Id, out var day) && day >= input.Today.AddDays(-FuturesDays)) || input.OpenResults.GetValueOrDefault(account.Id)?.Count > 0)
                found.Add(new(account.Id, account.Name, input.Live.ContainsKey(account.Id), null));
        }

        return found;

        OpenPosition Valued(FuturesPosition p)
        {
            var price = CoinPrice(input, p.Coin).Price;
            return new(p.Market, p.Long, p.Coin, p.Size, p.Margin, p.Margin * price, p.Leverage, p.EntryPrice, p.MarkPrice, p.Result, p.Result * price);
        }
    }

    private static IEnumerable<WealthPosition> LedgerCrypto(WealthInput input)
    {
        var names = input.Accounts.ToDictionary(a => a.Id, a => a.Name);
        foreach (var ((accountId, assetId), quantity) in CoinStock(input.Transactions, input.Assets, input.Openings, input.OwnTransfers))
        {
            var asset = input.Assets[assetId];
            if (input.Live.ContainsKey(accountId) && !input.CashOnly.Contains(accountId) && (!input.Covers.TryGetValue(accountId, out var covers) || covers.Contains(asset.Symbol.ToUpperInvariant()))) continue;
            var (price, day) = CoinPrice(input, asset.Symbol);
            yield return new WealthPosition(
                WealthClass.Crypto, asset.Name ?? asset.Symbol, asset.Symbol, accountId, names.GetValueOrDefault(accountId), quantity, price, price * quantity, day,
                CostOf(input, accountId, asset.Id, quantity), WealthBasis.Bookings, AssetId: asset.Id,
                Coin: asset.Symbol.ToUpperInvariant(), CoinPerUnit: 1m);
        }
    }

    /// <summary>Laufender Kurs, sonst der letzte bekannte mit seinem Tag: Bei einer Störung verschwände sonst ein Teil des Vermögens.</summary>
    private static (decimal? Price, DateOnly? Day) CoinPrice(WealthInput input, string symbol) =>
        input.LivePrice(symbol) is { } now ? (now, null) : input.LastPrices.GetValueOrDefault(symbol) is { } last ? (last.EurPrice, last.Day) : (null, null);

    /// <summary>Coins, die laut Buchungen noch da sind.</summary>
    public static IReadOnlyList<KeyValuePair<(Guid Account, Guid Asset), decimal>> CoinStock(
        IReadOnlyList<Transaction> transactions, IReadOnlyDictionary<Guid, Asset> assets, IReadOnlyList<OpeningBalance> openings, IReadOnlyDictionary<Guid, Guid>? ownTransfers) =>
        StockBook.Final(transactions, openings, ownTransfers, id => assets.GetValueOrDefault(id)?.Class is AssetClass.Crypto or AssetClass.Stablecoin).Where(b => b.Value >= Dust).ToList();

    /// <summary>Kaufpreis laut Buchungen, aber nur, wenn Menge und Anschaffung feststehen.</summary>
    private static decimal? CostOf(WealthInput input, Guid accountId, Guid assetId, decimal quantity)
    {
        var lots = input.Ledger.Lots.Where(l => l.AccountId == accountId && l.AssetId == assetId && l.RemainingQuantity > 0).ToList();
        if (lots.Count == 0 || Math.Abs(lots.Sum(l => l.RemainingQuantity) - quantity) > quantity * QuantityTolerance) return null;
        var open = input.Ledger.Findings.Any(f => f.AssetId == assetId && (f.AccountId is null || f.AccountId == accountId)
            && f.Kind is FindingKind.MissingPrice or FindingKind.UnknownAcquisition or FindingKind.UnknownInflow or FindingKind.NegativeHolding or FindingKind.UnmatchedTransferIn);
        return open ? null : lots.Sum(l => l.RemainingCostEur);
    }

    /// <summary>Wertpapiere im Bestand, die einen Coin abbilden, mit dem Zeitpunkt ihres letzten Kurses.</summary>
    public static IReadOnlyList<CoinQuote> CoinQuotes(IReadOnlyList<Transaction> transactions, IReadOnlyDictionary<Guid, Asset> assets, IReadOnlyDictionary<Guid, Quote> quotes)
    {
        var (books, traded) = Books(transactions, assets);
        var result = new List<CoinQuote>();
        foreach (var assetId in books.Where(b => b.Value.Quantity >= Dust).Select(b => b.Key.Asset).Distinct())
            if (CoinProducts.CoinOf(assets[assetId].Name) is { } coin && Latest(assetId, traded, quotes) is { } quote)
                // Handkurse kennen nur den Tag; dafür steht die Mitte des Handelstags.
                result.Add(new(assetId, coin, quote.AtUtc ?? new DateTimeOffset(quote.Day.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero)));
        return result;
    }

    private static Quote? Latest(Guid assetId, Dictionary<Guid, Quote> traded, IReadOnlyDictionary<Guid, Quote> quotes) =>
        new[] { quotes.GetValueOrDefault(assetId), traded.GetValueOrDefault(assetId) }.Where(q => q is not null).MaxBy(q => q!.Day);

    private static (Dictionary<(Guid Account, Guid Asset), Book> Books, Dictionary<Guid, Quote> Traded) Books(IReadOnlyList<Transaction> transactions, IReadOnlyDictionary<Guid, Asset> assets)
    {
        var books = new Dictionary<(Guid Account, Guid Asset), Book>();
        var traded = new Dictionary<Guid, Quote>();
        foreach (var t in transactions.Where(t => t.Status != TransactionStatus.Ignored).OrderBy(t => t.TimestampUtc))
        {
            var main = t.Legs.Where(l => !l.IsFee).ToList();
            foreach (var leg in main)
            {
                if (!IsSecurity(assets[leg.AssetId].Class)) continue;
                if (!books.TryGetValue((t.AccountId, leg.AssetId), out var book)) books[(t.AccountId, leg.AssetId)] = book = new Book();
                var eur = EurAmount(t, main, leg, assets);
                var fee = t.Legs.Where(l => l.IsFee && assets[l.AssetId].Symbol == "EUR").Sum(l => l.Amount);
                book.Add(leg, eur + (leg.Direction == LegDirection.In ? fee : 0m), t.Status == TransactionStatus.NeedsReview);
                if (eur is { } value) traded[leg.AssetId] = new Quote(value / leg.Amount, BerlinTime.DateOf(t.TimestampUtc), t.TimestampUtc);
            }
        }

        return (books, traded);
    }

    /// <summary>Kurs, zu dem eine Buchung dieses Papier gegen Euro gehandelt hat.</summary>
    internal static decimal? TradedPrice(Transaction t, Guid assetId, IReadOnlyDictionary<Guid, Asset> assets)
    {
        var main = t.Legs.Where(l => !l.IsFee).ToList();
        return main.FirstOrDefault(l => l.AssetId == assetId) is { } leg ? EurAmount(t, main, leg, assets) / leg.Amount : null;
    }

    private static decimal? EurAmount(Transaction t, List<TransactionLeg> main, TransactionLeg leg, IReadOnlyDictionary<Guid, Asset> assets) =>
        t.Type is TransactionType.Buy or TransactionType.Sell && main.Count == 2
            && main.Single(l => l != leg) is var other && assets.GetValueOrDefault(other.AssetId) is { Class: AssetClass.Fiat, Symbol: "EUR" } ? other.Amount : null;

    private static IEnumerable<WealthPosition> Securities(WealthInput input)
    {
        var names = input.Accounts.ToDictionary(a => a.Id, a => a.Name);
        var (books, traded) = Books(input.Transactions, input.Assets);
        foreach (var ((accountId, assetId), book) in books)
        {
            if (input.Papers.ContainsKey(accountId)) continue;
            // Negativ heißt: Käufe fehlen im Export. Das ist kein Bestand, aber auch nicht zu verschweigen.
            if (Math.Abs(book.Quantity) < Dust) continue;
            var asset = input.Assets[assetId];
            var quote = Latest(assetId, traded, input.Quotes);
            var known = book.Quantity > 0;
            var (price, day, coin, perUnit) = PriceOf(input, asset, quote);
            yield return new WealthPosition(
                WealthClass.Securities, asset.Name ?? asset.Symbol, asset.Isin ?? asset.Symbol, accountId, names.GetValueOrDefault(accountId), known ? book.Quantity : null,
                price, known ? price * book.Quantity : null, day, known ? book.Cost : null, WealthBasis.Bookings, book.Uncertain || !known, assetId, Coin: coin, CoinPerUnit: perUnit);
        }
    }

    /// <summary>Depot, wie der Broker es gerade nennt; es ersetzt den Bestand laut Buchungen. Den Kaufpreis kennen die Buchungen genauer, solange die Menge passt.</summary>
    private static IEnumerable<WealthPosition> LivePapers(WealthInput input)
    {
        var byIsin = input.Assets.Values.Where(a => a.Isin is not null && IsSecurity(a.Class)).GroupBy(a => a.Isin!, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var (books, traded) = Books(input.Transactions, input.Assets);
        foreach (var account in input.Accounts)
            foreach (var paper in input.Papers.GetValueOrDefault(account.Id) ?? [])
            {
                var asset = byIsin.GetValueOrDefault(paper.Isin);
                var told = paper.EurPrice is { } p ? new Quote(p, BerlinTime.DateOf(paper.PricedAtUtc ?? DateTimeOffset.MinValue), paper.PricedAtUtc) : null;
                var known = asset is null || paper.Bond ? null : Latest(asset.Id, traded, input.Quotes);
                var quote = told is null || (paper.PricedAtUtc is not null && known?.Day > told.Day) ? known : told;
                var (price, day, coin, perUnit) = asset is not null && !paper.Bond && ReferenceEquals(quote, known) ? PriceOf(input, asset, quote) : (quote?.EurPrice, paper.PricedAtUtc is null ? null : quote?.Day, null, null);
                var book = asset is null ? null : books.GetValueOrDefault((account.Id, asset.Id));
                var cost = book?.Cost is { } c && Math.Abs(book.Quantity - paper.Quantity) <= paper.Quantity * QuantityTolerance ? c : paper.CostPrice * paper.Quantity;
                yield return new WealthPosition(
                    WealthClass.Securities, asset?.Name ?? paper.Name, paper.Isin, account.Id, account.Name, paper.Quantity, price, price * paper.Quantity, day, cost, WealthBasis.Exchange,
                    AssetId: asset?.Id, Coin: coin, CoinPerUnit: perUnit);
            }
    }

    /// <summary>Bildet das Papier einen Coin ab, gilt dessen aktueller Kurs statt eines alten Handelskurses.</summary>
    private static (decimal? Price, DateOnly? Day, string? Coin, decimal? PerUnit) PriceOf(WealthInput input, Asset asset, Quote? quote) =>
        quote is not null && input.CoinThen?.GetValueOrDefault(asset.Id) is > 0 and var then && CoinProducts.CoinOf(asset.Name) is { } symbol && input.LivePrice(symbol) is { } now
            ? (quote.EurPrice / then * now, null, symbol, quote.EurPrice / then) : (quote?.EurPrice, quote?.Day, null, null);

    private static bool IsSecurity(AssetClass c) => c is AssetClass.Stock or AssetClass.Etf or AssetClass.Etn or AssetClass.Derivative;

    private static List<CashHint> CashHints(WealthInput input)
    {
        var entered = input.Possessions.Where(p => p.Class == WealthClass.Cash && p.AccountId is not null).Select(p => p.AccountId!.Value).ToHashSet();
        var used = input.Transactions.Select(t => t.AccountId).ToHashSet();
        return input.Accounts.Where(a => a.Type == AccountType.Broker && used.Contains(a.Id) && !input.Live.ContainsKey(a.Id) && !entered.Contains(a.Id))
            .Select(a => new CashHint(a.Id, a.Name)).ToList();
    }

    /// <summary>Menge und durchschnittlicher Kaufpreis eines Wertpapiers; ohne bekannten Preis eines Zugangs ist der Kaufpreis offen.</summary>
    private sealed class Book
    {
        public decimal Quantity { get; private set; }
        public decimal? Cost { get; private set; } = 0m;
        public bool Uncertain { get; private set; }

        public void Add(TransactionLeg leg, decimal? eur, bool needsReview)
        {
            Uncertain |= needsReview;
            if (leg.Direction == LegDirection.In)
            {
                Quantity += leg.Amount;
                Cost += eur;
                return;
            }

            Cost = Quantity > 0 ? Cost * Math.Max(0m, 1m - leg.Amount / Quantity) : null;
            Quantity -= leg.Amount;
            // Ganz verkauft: Der nächste Kauf beginnt mit einem neuen, bekannten Preis.
            if (Math.Abs(Quantity) < Dust) (Quantity, Cost) = (0m, 0m);
        }
    }
}
