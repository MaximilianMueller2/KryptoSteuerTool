using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Model;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Application.Wealth;

/// <param name="Values">Wert am Ende jedes Tages ab <see cref="WealthHistory.Start"/>; <c>null</c>, solange nichts bekannt ist.</param>
/// <param name="Gain">Gewinn seit dem ersten Tag (Kurse, Erträge, Futures, abzüglich Gebühren), ohne Ein- und Auszahlungen; <c>null</c> bei Bereichen ohne Buchungen.</param>
public sealed record WealthClassHistory(WealthClass Class, IReadOnlyList<decimal?> Values, IReadOnlyList<decimal>? Gain);

/// <param name="WithoutPrice">Coins und Papiere, für die es an keinem Tag einen Kurs gibt; sie zählen nicht mit.</param>
/// <param name="Incomplete">Nicht alle Kurse waren abrufbar; ein späterer Versuch kann den Verlauf ergänzen.</param>
public sealed record WealthHistory(DateOnly Start, IReadOnlyList<WealthClassHistory> Classes, IReadOnlyList<string> WithoutPrice, bool Incomplete = false)
{
    /// <summary>Frühere Kurse werden noch geladen; gleich noch einmal fragen.</summary>
    public bool Refreshing { get; init; }
}

/// <summary>Alles, was der <see cref="WealthHistoryBuilder"/> braucht.</summary>
/// <param name="Now">Heutige Positionen aus dem Cockpit; ihr Bestand gilt nach der letzten Buchung eines Kontos.</param>
public sealed record WealthHistoryInput(IReadOnlyList<Transaction> Transactions, IReadOnlyDictionary<Guid, Asset> Assets, IReadOnlyList<WealthPosition> Now, DateOnly Today)
{
    public IReadOnlyList<OpeningBalance> Openings { get; init; } = [];
    /// <summary>Abgänge, die laut Nutzer auf ein eigenes Konto gingen: Buchung und Zielkonto.</summary>
    public IReadOnlyDictionary<Guid, Guid>? OwnTransfers { get; init; }
    public IReadOnlyList<WealthSnapshot> Snapshots { get; init; } = [];
    /// <summary>Weitere bekannte Kurse je Asset: aus der Steuer oder von Hand eingetragen.</summary>
    public IReadOnlyDictionary<Guid, IReadOnlyList<Quote>> Quotes { get; init; } = new Dictionary<Guid, IReadOnlyList<Quote>>();
    /// <summary>Festgehaltener Gewinn oder Verlust offener Futures je Tag.</summary>
    public IReadOnlyList<SeriesPoint> OpenFutures { get; init; } = [];
    /// <summary>Heute war er abrufbar; sonst fehlt er im heutigen Wert und das ist weder Gewinn noch Verlust.</summary>
    public bool OpenFuturesKnown { get; init; } = true;
    /// <summary>Festgehaltene Summe der eigenen Einträge in Bereichen, die auch Buchungen haben.</summary>
    public IReadOnlyDictionary<WealthClass, IReadOnlyList<SeriesPoint>> Manual { get; init; } = new Dictionary<WealthClass, IReadOnlyList<SeriesPoint>>();
}

/// <summary>
/// Rechnet den Wert von Krypto und Wertpapieren für jeden Tag seit der ersten Buchung aus Bestand und Tageskurs nach und trennt Gewinn von Ein- und Auszahlungen.
/// Reine Funktion, nur Anzeige. Unbekanntes wird nie zu Gewinn oder Verlust: Coins ohne Kurs bleiben außen vor, Bestände ohne Herkunft zählen als Einzahlung.
/// </summary>
public sealed class WealthHistoryBuilder
{
    private readonly WealthHistoryInput _in;
    private readonly DateOnly _start;
    private readonly int _days;
    private readonly DateOnly? _firstSnapshot;
    private readonly List<Transaction>[] _byDay = [];
    private readonly Dictionary<Guid, Holding> _holdings = [];
    private readonly Dictionary<Guid, Asset> _assets;
    private readonly StockBook _book;
    private int _today;

    /// <summary>Bestand eines Assets über alle Konten je Tag, dazu Änderungen, die keine Buchung erklärt.</summary>
    private sealed class Holding(int days)
    {
        public decimal[] Quantity { get; } = new decimal[days];
        public decimal[] Unexplained { get; } = new decimal[days];
        public int First { get; private set; } = int.MaxValue;
        public int Last { get; private set; } = -1;
        public void Touch(int day) => (First, Last) = (Math.Min(First, day), Math.Max(Last, day));
    }

    public WealthHistoryBuilder(WealthHistoryInput input)
    {
        _in = input;
        _assets = new Dictionary<Guid, Asset>(input.Assets);
        _book = new StockBook(id => ClassOf(id) is not null, input.OwnTransfers, (key, amount) =>
        {
            HoldingOf(key.Asset).Unexplained[_today] += amount;
            HoldingOf(key.Asset).Touch(_today);
        });
        var bookings = input.Transactions.Where(t => t.Status != TransactionStatus.Ignored).Select(t => (Tx: t, Day: BerlinTime.DateOf(t.TimestampUtc)))
            .Where(x => x.Day <= input.Today && x.Tx.Legs.Any(l => ClassOf(l.AssetId) is not null)).OrderBy(x => x.Tx.TimestampUtc).ToList();
        _firstSnapshot = input.Snapshots.Count > 0 ? input.Snapshots.Min(s => s.Day) : null;
        if (bookings.Count == 0 && _firstSnapshot is null) return;
        var first = bookings.Count > 0 ? bookings[0].Day : input.Today;
        _start = _firstSnapshot < first ? _firstSnapshot.Value : first;
        _days = input.Today.DayNumber - _start.DayNumber + 1;
        _byDay = Enumerable.Range(0, _days).Select(_ => new List<Transaction>()).ToArray();
        foreach (var (t, day) in bookings) _byDay[Index(day)].Add(t);
        // Ein eigenes Konto, auf das übertragen wurde, kennt die App bis zu diesem Übertrag, auch ohne eigene Buchung.
        var known = bookings.Select(b => (Account: b.Tx.AccountId, b.Day)).Concat(bookings.Where(b => input.OwnTransfers?.ContainsKey(b.Tx.Id) == true).Select(b => (Account: input.OwnTransfers![b.Tx.Id], b.Day)));
        Replay(known.GroupBy(b => b.Account).ToDictionary(g => g.Key, g => Index(g.Max(b => b.Day))));
    }

    /// <summary>Coins und Zeiträume, deren Tageskurse gebraucht werden.</summary>
    public IReadOnlyDictionary<string, (DateOnly From, DateOnly To)> Needs
    {
        get
        {
            var needs = new Dictionary<string, (DateOnly From, DateOnly To)>(StringComparer.OrdinalIgnoreCase);
            foreach (var (id, h) in _holdings)
            {
                if (h.Last < 0 || CoinOf(_assets[id]) is not { } coin) continue;
                var (from, to) = (_start.AddDays(h.First), _start.AddDays(h.Last));
                needs[coin] = needs.TryGetValue(coin, out var n) ? (n.From < from ? n.From : from, n.To > to ? n.To : to) : (from, to);
            }

            return needs;
        }
    }

    /// <param name="coinPrice">Euro-Kurs eines Coins am Ende eines Tages oder <c>null</c>.</param>
    public WealthHistory? Build(Func<string, DateOnly, decimal?> coinPrice)
    {
        if (_days == 0) return null;
        var prices = _holdings.ToDictionary(h => h.Key, h => PricesOf(h.Key, h.Value, coinPrice));
        var classes = new List<WealthClassHistory>();
        foreach (var c in Enum.GetValues<WealthClass>())
        {
            var held = _holdings.Where(h => ClassOf(h.Key) == c).ToList();
            if (held.Count > 0) classes.Add(Computed(c, held, prices));
            else if (_in.Now.Any(p => p.Class == c) || _in.Snapshots.Any(s => s.Class == c)) classes.Add(Recorded(c));
        }

        var missing = _holdings.Where(h => h.Value.Quantity.Any(q => q != 0) && prices[h.Key].All(p => p is null)).Select(h => _assets[h.Key].Name ?? _assets[h.Key].Symbol);
        return new WealthHistory(_start, classes, missing.Distinct().Order(StringComparer.Ordinal).ToList());
    }

    private int Index(DateOnly day) => Math.Max(0, day.DayNumber - _start.DayNumber);

    private WealthClass? ClassOf(Guid asset) => _assets.GetValueOrDefault(asset)?.Class switch
    {
        AssetClass.Crypto or AssetClass.Stablecoin => WealthClass.Crypto,
        AssetClass.Stock or AssetClass.Etf or AssetClass.Etn or AssetClass.Derivative => WealthClass.Securities,
        _ => null,
    };

    private static string? CoinOf(Asset asset) => asset.Class is AssetClass.Crypto or AssetClass.Stablecoin ? asset.Symbol.ToUpperInvariant() : CoinProducts.CoinOf(asset.Name);

    private Holding HoldingOf(Guid asset) => _holdings.TryGetValue(asset, out var h) ? h : _holdings[asset] = new Holding(_days);

    /// <summary>Spielt alle Buchungen Tag für Tag durch.</summary>
    private void Replay(Dictionary<Guid, int> lastBooking)
    {
        var now = Current();
        // Ohne Buchungen weiß die App erst seit dem ersten festgehaltenen Stand von einem Konto.
        foreach (var account in now.Keys.Select(k => k.Account).Distinct()) lastBooking.TryAdd(account, (_firstSnapshot is { } s ? Index(s) : _days - 1) - 1);
        var openings = StockBook.ByDay(_in.Openings);
        for (var day = 0; day < _days; day++)
        {
            _today = day;
            foreach (var t in _byDay[day])
                foreach (var leg in t.Legs.Where(l => ClassOf(l.AssetId) is not null)) HoldingOf(leg.AssetId).Touch(day);
            var date = _start.AddDays(day);
            // Ein Anfangsbestand kann vor der ersten Buchung liegen.
            _book.Day(day == 0 ? openings.Where(o => o.Key <= date).SelectMany(o => o) : openings[date], _byDay[day]);
            foreach (var (account, last) in lastBooking)
                if (day == Math.Min(last + 1, _days - 1))
                    foreach (var key in _book.Balance.Keys.Concat(now.Keys).Where(k => k.Account == account).Distinct().ToList())
                        if (now.GetValueOrDefault(key) - _book.Balance.GetValueOrDefault(key) is var difference and not 0) _book.Correct(key, difference);

            foreach (var ((_, asset), quantity) in _book.Balance)
            {
                if (quantity == 0) continue;
                var h = HoldingOf(asset);
                h.Quantity[day] += quantity;
                h.Touch(day);
            }
        }
    }

    private Dictionary<(Guid Account, Guid Asset), decimal> Current()
    {
        var now = new Dictionary<(Guid Account, Guid Asset), decimal>();
        var unknown = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in _in.Now)
        {
            if (p.Basis is WealthBasis.Manual or WealthBasis.OpenFutures or WealthBasis.Estimated || p.AccountId is not { } account || p.Quantity is not { } quantity || p.Class is not (WealthClass.Crypto or WealthClass.Securities)) continue;
            // Coins, die nur die Börse kennt, haben noch kein Asset.
            var symbol = p.Symbol ?? p.Name;
            var id = p.AssetId ?? (unknown.TryGetValue(symbol, out var u) ? u : unknown[symbol] = Guid.NewGuid());
            _assets.TryAdd(id, new Asset { Id = id, Symbol = symbol, Class = p.Class == WealthClass.Securities ? AssetClass.Stock : AssetClass.Crypto });
            now[(account, id)] = now.GetValueOrDefault((account, id)) + quantity;
        }

        return now;
    }

    private static decimal Signed(TransactionLeg leg) => leg.Direction == LegDirection.In ? leg.Amount : -leg.Amount;

    /// <summary>Kurs je Tag: Tageskurs des Coins, sonst der letzte bekannte; heute der laufende Kurs.</summary>
    private decimal?[] PricesOf(Guid id, Holding h, Func<string, DateOnly, decimal?> coinPrice)
    {
        var asset = _assets[id];
        var prices = new decimal?[_days];
        if (h.Last < 0) return prices;
        var coin = CoinOf(asset);
        var own = coin is not null && ClassOf(id) == WealthClass.Crypto;
        var quotes = QuotesOf(id);
        decimal? last = null;
        for (var day = 0; day <= h.Last; day++)
        {
            var date = _start.AddDays(day);
            if (quotes.TryGetValue(date, out var quote)) last = quote;
            // Zwischen zwei Handelskursen folgt ein Fonds dem Coin, den er abbildet.
            else if (!own && coin is not null && last is not null && coinPrice(coin, date) is { } now && coinPrice(coin, date.AddDays(-1)) is > 0 and var before) last *= now / before;
            if (own && day >= h.First && coinPrice(coin!, date) is { } price) last = price;
            prices[day] = last;
        }

        if (h.Last == _days - 1)
        {
            var positions = _in.Now.Where(p => p.Basis is not (WealthBasis.Manual or WealthBasis.Estimated) && (p.AssetId ?? Guid.Empty) == id || p.AssetId is null && p.Symbol == asset.Symbol && p.Quantity is not null).ToList();
            if (positions.Count > 0) prices[^1] = positions[0].PriceEur;
        }

        return prices;
    }

    private Dictionary<DateOnly, decimal> QuotesOf(Guid id)
    {
        var quotes = new Dictionary<DateOnly, decimal>();
        if (ClassOf(id) == WealthClass.Securities)
            foreach (var t in _byDay.SelectMany(d => d))
                if (WealthBuilder.TradedPrice(t, id, _assets) is { } price) quotes[BerlinTime.DateOf(t.TimestampUtc)] = price;
        foreach (var q in _in.Quotes.GetValueOrDefault(id) ?? []) quotes[q.Day] = q.EurPrice;
        return quotes;
    }

    private WealthClassHistory Computed(WealthClass c, List<KeyValuePair<Guid, Holding>> held, Dictionary<Guid, decimal?[]> prices)
    {
        var values = new decimal?[_days];
        var gain = new decimal[_days];
        var paid = 0m;
        var (open, entered) = c == WealthClass.Crypto ? OpenFutures() : (new decimal[_days], new decimal[_days]);
        for (var day = 0; day < _days; day++)
        {
            var value = open[day];
            paid += entered[day];
            foreach (var (id, h) in held)
            {
                var price = prices[id][day];
                value += h.Quantity[day] * price ?? 0m;
                paid += h.Unexplained[day] * price ?? 0m;
                if (day == 0) continue;
                // Ein Kurs taucht auf oder verschwindet: weder Gewinn noch Verlust.
                var before = prices[id][day - 1];
                if (before is null) paid += h.Quantity[day - 1] * price ?? 0m;
                else if (price is null) paid -= h.Quantity[day - 1] * before.Value;
            }

            foreach (var t in _byDay[day]) paid += PaidIn(t, c, id => prices[id][day]);
            var manual = Manual(c, day);
            values[day] = value + manual;
            gain[day] = value - paid;
        }

        return new WealthClassHistory(c, values, gain);
    }

    /// <summary>Stand offener Futures je Tag. Was bei der ersten Aufzeichnung schon da war, entstand an unbekannten Tagen und zählt nicht als Gewinn dieses Tages.</summary>
    private (decimal[] Open, decimal[] Entered) OpenFutures()
    {
        var (open, entered) = (new decimal[_days], new decimal[_days]);
        var recorded = _in.OpenFutures.Where(p => p.Day >= _start && p.Day < _in.Today).ToDictionary(p => Index(p.Day), p => p.Value);
        var known = false;
        for (var day = 0; day < _days; day++)
        {
            var before = day > 0 ? open[day - 1] : 0m;
            var today = day == _days - 1;
            decimal? now = !today ? recorded.TryGetValue(day, out var r) ? r : null
                : _in.OpenFuturesKnown ? _in.Now.Where(p => p.Basis == WealthBasis.OpenFutures).Sum(p => p.ValueEur ?? 0m) : null;
            open[day] = now ?? (today ? 0m : before);
            if (!known && now is not null || today && now is null) entered[day] = open[day] - before;
            known |= now is not null;
        }

        return (open, entered);
    }

    /// <summary>Geld, das eine Buchung in den Bereich bringt (positiv) oder herausnimmt. Tausch, Erträge, Futures und Gebühren sind keine Einzahlung.</summary>
    private decimal PaidIn(Transaction t, WealthClass c, Func<Guid, decimal?> price)
    {
        var legs = t.Legs.Where(l => ClassOf(l.AssetId) == c).ToList();
        if (legs.Count == 0) return 0m;
        // Mit einem Coin ohne Kurs im Spiel zählt nur, was die bekannten Coins verlässt oder erreicht.
        if (legs.Any(l => price(l.AssetId) is null)) return legs.Sum(l => Signed(l) * price(l.AssetId) ?? 0m);
        if (t.Type is TransactionType.FuturesPnL or TransactionType.FundingFee or TransactionType.Liquidation or TransactionType.Fee or TransactionType.Staking or TransactionType.Lending
            or TransactionType.Airdrop or TransactionType.Mining or TransactionType.Bonus or TransactionType.Interest or TransactionType.Dividend or TransactionType.Tax) return 0m;
        var euro = t.Legs.Where(l => _assets.GetValueOrDefault(l.AssetId) is { Class: AssetClass.Fiat, Symbol: "EUR" }).ToList();
        if (euro.Count > 0) return -euro.Sum(Signed);
        var main = legs.Where(l => !l.IsFee).ToList();
        if (main.Count > 1 && main.Any(l => l.Direction == LegDirection.In) && main.Any(l => l.Direction == LegDirection.Out)) return 0m;
        return main.Where(l => _book.OwnTarget(t, l) is null).Sum(l => Signed(l) * price(l.AssetId)!.Value);
    }

    /// <summary>Summe der eigenen Einträge und geschätzten Sparpläne eines Bereichs an diesem Tag; beides steht in keiner Buchung.</summary>
    private decimal Manual(WealthClass c, int day)
    {
        var date = _start.AddDays(day);
        if (day < _days - 1 && _in.Manual.GetValueOrDefault(c)?.LastOrDefault(p => p.Day <= date) is { } point && point != default) return point.Value;
        return _in.Now.Where(p => p.Class == c && p.Basis is WealthBasis.Manual or WealthBasis.Estimated && (p.ValuedOn is null || p.ValuedOn <= date)).Sum(p => p.ValueEur ?? 0m);
    }

    /// <summary>Bereiche ohne Buchungen: festgehaltene Stände, heute die aktuelle Summe.</summary>
    private WealthClassHistory Recorded(WealthClass c)
    {
        var values = new decimal?[_days];
        var byDay = _in.Snapshots.GroupBy(s => s.Day).ToDictionary(g => g.Key, g => g.FirstOrDefault(s => s.Class == c)?.ValueEur ?? 0m);
        decimal? last = null;
        for (var day = 0; day < _days; day++)
        {
            if (byDay.TryGetValue(_start.AddDays(day), out var value)) last = value;
            values[day] = last;
        }

        values[^1] = (c == WealthClass.Debt ? -1 : 1) * _in.Now.Where(p => p.Class == c).Sum(p => p.ValueEur ?? 0m);
        return new WealthClassHistory(c, values, null);
    }
}
