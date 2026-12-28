using System.Globalization;
using System.Text.Json;

namespace KryptoSteuer.Application.Equities;

/// <summary>Zahlen eines Unternehmens über zwölf Monate samt Stand der Bilanz am letzten Tag, in der Währung des Berichts. Was nicht gemeldet ist, bleibt <c>null</c>, nie 0.</summary>
/// <param name="End">Letzter Tag des Zeitraums.</param>
/// <param name="Quarters">So viele Quartale sind neuer als der letzte Jahresbericht.</param>
public sealed record CompanyPeriod(DateOnly End, int Quarters)
{
    public decimal? Revenue { get; init; }
    public decimal? NetIncome { get; init; }
    public decimal? OperatingIncome { get; init; }
    public decimal? GrossProfit { get; init; }
    public decimal? OperatingCash { get; init; }
    public decimal? Capex { get; init; }
    public decimal? Interest { get; init; }
    public decimal? Assets { get; init; }
    public decimal? Equity { get; init; }
    public decimal? Cash { get; init; }
    public decimal? Debt { get; init; }
    public decimal? CurrentAssets { get; init; }
    public decimal? CurrentLiabilities { get; init; }
    public decimal? DilutedShares { get; init; }
}

/// <param name="Shares">Ausgegebene Aktien laut letzter Meldung.</param>
/// <param name="Years">Geschäftsjahre, ältestes zuerst.</param>
/// <param name="Latest">Die letzten zwölf Monate; ohne neuere Quartale das letzte Geschäftsjahr.</param>
public sealed record CompanyNumbers(string Name, string Currency, decimal? Shares, IReadOnlyList<CompanyPeriod> Years, CompanyPeriod? Latest);

/// <summary>Liest die Pflichtmeldungen eines Unternehmens bei der US-Börsenaufsicht (<c>/api/xbrl/companyfacts/</c>), nach US-Regeln und nach IFRS. Reine Funktion.</summary>
public static class SecFacts
{
    private const int MaxYears = 10, Slack = 7;

    private static readonly HashSet<string> Annual = ["10-K", "10-K/A", "10-KT", "20-F", "20-F/A", "40-F", "40-F/A"];

    private sealed record Fact(DateOnly? Start, DateOnly End, decimal Value, bool Annual, DateOnly Filed)
    {
        public int Days => Start is { } s ? End.DayNumber - s.DayNumber + 1 : 0;
    }

    /// <summary>Namen einer Kennzahl. <c>Largest</c>: Teil und Summe können beide gemeldet sein, die Summe zählt. Danach kommt der erste vorhandene aus <c>Then</c>.</summary>
    private sealed record Metric(string[] Largest, params string[] Then);

    private sealed record Names(
        Metric Revenue, Metric NetIncome, Metric OperatingIncome, Metric GrossProfit, Metric Cost, Metric OperatingCash, Metric Capex, Metric Interest, Metric Assets, Metric Equity, Metric Cash, Metric Securities,
        Metric LongDebt, Metric ShortDebt, Metric[] ShortParts, Metric AllDebt, Metric CurrentAssets, Metric CurrentLiabilities, Metric DilutedShares);

    private static Metric First(params string[] names) => new([], names);

    private static readonly Names Us = new(
        new(["Revenues", "RevenueFromContractWithCustomerExcludingAssessedTax", "SalesRevenueNet"], "RevenuesNetOfInterestExpense", "RevenueFromContractWithCustomerIncludingAssessedTax", "SalesRevenueGoodsNet"),
        First("NetIncomeLoss", "NetIncomeLossAvailableToCommonStockholdersBasic", "ProfitLoss"), First("OperatingIncomeLoss"), First("GrossProfit"), First("CostOfRevenue", "CostOfGoodsAndServicesSold", "CostOfGoodsSold"),
        First("NetCashProvidedByUsedInOperatingActivities", "NetCashProvidedByUsedInOperatingActivitiesContinuingOperations"), First("PaymentsToAcquirePropertyPlantAndEquipment", "PaymentsToAcquireProductiveAssets"),
        First("InterestExpense", "InterestExpenseNonoperating", "InterestExpenseDebt"), First("Assets"), First("StockholdersEquity", "StockholdersEquityIncludingPortionAttributableToNoncontrollingInterest"),
        First("CashAndCashEquivalentsAtCarryingValue", "CashCashEquivalentsRestrictedCashAndRestrictedCashEquivalents", "Cash"), First("MarketableSecuritiesCurrent", "ShortTermInvestments", "AvailableForSaleSecuritiesDebtSecuritiesCurrent"),
        First("LongTermDebtNoncurrent", "LongTermDebtAndCapitalLeaseObligations"), First("DebtCurrent"), [First("LongTermDebtCurrent", "LongTermDebtAndCapitalLeaseObligationsCurrent"), First("CommercialPaper", "ShortTermBorrowings")], First("LongTermDebt"),
        First("AssetsCurrent"), First("LiabilitiesCurrent"), First("WeightedAverageNumberOfDilutedSharesOutstanding"));

    private static readonly Names Ifrs = new(
        new(["Revenue"], "RevenueFromContractsWithCustomers"), First("ProfitLossAttributableToOwnersOfParent", "ProfitLoss"), First("ProfitLossFromOperatingActivities"), First("GrossProfit"), First("CostOfSales"),
        First("CashFlowsFromUsedInOperatingActivities"), First("PurchaseOfPropertyPlantAndEquipmentClassifiedAsInvestingActivities", "PurchaseOfPropertyPlantAndEquipmentIntangibleAssetsOtherThanGoodwillInvestmentPropertyAndOtherNoncurrentAssets"),
        First("InterestExpense", "FinanceCosts"), First("Assets"), First("EquityAttributableToOwnersOfParent", "Equity"), First("CashAndCashEquivalents"), First("CurrentFinancialAssets", "OtherCurrentFinancialAssets"),
        First("NoncurrentPortionOfNoncurrentBorrowings", "LongtermBorrowings"), First("CurrentBorrowingsAndCurrentPortionOfNoncurrentBorrowings"), [First("CurrentPortionOfNoncurrentBorrowings", "CurrentPortionOfLongtermBorrowings"), First("ShorttermBorrowings")],
        First("Borrowings"), First("CurrentAssets"), First("CurrentLiabilities"), First("AdjustedWeightedAverageShares", "WeightedAverageShares"));

    public static CompanyNumbers Read(JsonElement root)
    {
        var facts = root.GetProperty("facts");
        var all = new[] { (Names: Us, Key: "us-gaap"), (Names: Ifrs, Key: "ifrs-full") }.Where(t => facts.TryGetProperty(t.Key, out _)).Select(t => new Reader(facts.GetProperty(t.Key), t.Names)).ToArray();
        var name = root.TryGetProperty("entityName", out var n) ? n.GetString() ?? "" : "";
        // Wer die Rechnungslegung gewechselt hat, meldet beides; es gilt die neuere.
        return all.OrderByDescending(r => r.LastYear).FirstOrDefault(r => r.LastYear != default) is { } reader ? reader.Build(name, Outstanding(facts)) : new(name, "", null, [], null);
    }

    private static Fact? Outstanding(JsonElement facts) =>
        facts.TryGetProperty("dei", out var dei) && dei.TryGetProperty("EntityCommonStockSharesOutstanding", out var concept) && concept.GetProperty("units").TryGetProperty("shares", out var rows)
            ? Parse(rows).Where(f => f.Value > 0).OrderBy(f => f.End).ThenBy(f => f.Filed).LastOrDefault() : null;

    private static Fact[] Parse(JsonElement rows) =>
    [
        .. rows.EnumerateArray().Where(r => r.TryGetProperty("val", out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDecimal(out _))
            .Select(r => new Fact(r.TryGetProperty("start", out var s) ? Day(s) : null, Day(r.GetProperty("end")), r.GetProperty("val").GetDecimal(), Annual.Contains(r.GetProperty("form").GetString() ?? ""), Day(r.GetProperty("filed")))),
    ];

    private static DateOnly Day(JsonElement e) => DateOnly.ParseExact(e.GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static bool Near(DateOnly a, DateOnly b) => Math.Abs(a.DayNumber - b.DayNumber) <= Slack;

    private sealed class Reader
    {
        private readonly JsonElement _taxonomy;
        private readonly Names _names;
        private readonly string _currency;
        private readonly Dictionary<string, Fact[]> _read = [];

        public DateOnly LastYear { get; }

        public Reader(JsonElement taxonomy, Names names)
        {
            (_taxonomy, _names) = (taxonomy, names);
            _currency = CurrencyOf(taxonomy, names);
            LastYear = Ends().LastOrDefault();
        }

        /// <summary>Manche melden zusätzlich umgerechnete Werte; es gilt die Währung mit den meisten Angaben zu Umsatz und Gewinn.</summary>
        private static string CurrencyOf(JsonElement taxonomy, Names names) =>
            new[] { names.Revenue, names.NetIncome }.SelectMany(m => m.Largest.Concat(m.Then)).Where(c => taxonomy.TryGetProperty(c, out _))
                .SelectMany(c => taxonomy.GetProperty(c).GetProperty("units").EnumerateObject()).Where(u => u.Name.Length == 3).GroupBy(u => u.Name)
                .OrderByDescending(g => g.Sum(u => u.Value.GetArrayLength())).ThenBy(g => g.Key == "USD").FirstOrDefault()?.Key ?? "";

        public CompanyNumbers Build(string name, Fact? outstanding)
        {
            CompanyPeriod[] years = [.. Ends().TakeLast(MaxYears).Select(end => Period(end, 0, m => Flow(m, f => f.Annual && f.Days is >= 340 and <= 380 && Near(f.End, end))))];
            var latest = Trailing(years[^1]) ?? years[^1];
            // Wer mehrere Aktiengattungen meldet, nennt auf dem Deckblatt keine Gesamtzahl; dann läge dort nur eine jahrealte.
            var fresh = outstanding is { } o && o.End >= latest.End.AddDays(-Slack) ? o.Value : (decimal?)null;
            return new(name, _currency, fresh ?? (latest.DilutedShares > 0 ? latest.DilutedShares : null) ?? years.LastOrDefault(y => y.DilutedShares > 0)?.DilutedShares, years, latest);
        }

        private DateOnly[] Ends()
        {
            var ends = new List<DateOnly>();
            foreach (var end in All(_names.Revenue).Concat(All(_names.NetIncome)).Where(f => f.Annual && f.Days is >= 340 and <= 380).Select(f => f.End).Order())
                if (ends.Count == 0 || !Near(ends[^1], end)) ends.Add(end);
            return [.. ends];
        }

        /// <summary>Letztes Jahr plus die neuen Quartale minus dieselben des Vorjahres; <c>null</c> ohne neuere Quartale.</summary>
        private CompanyPeriod? Trailing(CompanyPeriod year)
        {
            // Das laufende Jahr beginnt am Tag nach dem letzten Geschäftsjahr.
            var now = All(_names.NetIncome).Concat(All(_names.Revenue)).Where(f => f.Start is { } s && Near(s, year.End.AddDays(1)) && f.End > year.End).OrderByDescending(f => f.End).FirstOrDefault();
            if (now is null || now.Days > 300) return null;
            decimal? Sum(Metric m)
            {
                var full = Flow(m, f => f.Annual && f.Days is >= 340 and <= 380 && Near(f.End, year.End));
                var fresh = Flow(m, f => f.Start is { } s && Near(s, now.Start!.Value) && Near(f.End, now.End));
                var old = Flow(m, f => f.Start is { } s && Near(s, now.Start!.Value.AddYears(-1)) && Near(f.End, now.End.AddYears(-1)));
                return full + fresh - old;
            }

            var period = Period(now.End, (int)Math.Round(now.Days / 91.0), Sum);
            // Ohne Umsatz oder Gewinn für dieselben Monate wäre das Bild schief; dann gilt der Jahresbericht.
            return period is { Revenue: not null, NetIncome: not null } ? period with { DilutedShares = Flow(_names.DilutedShares, f => Near(f.End, now.End), "shares") ?? year.DilutedShares } : null;
        }

        private CompanyPeriod Period(DateOnly end, int quarters, Func<Metric, decimal?> flow)
        {
            decimal? At(Metric m) => Flow(m, f => f.Start is null && Near(f.End, end));
            var revenue = flow(_names.Revenue);
            return new(end, quarters)
            {
                Revenue = revenue, NetIncome = flow(_names.NetIncome), OperatingIncome = flow(_names.OperatingIncome), GrossProfit = flow(_names.GrossProfit) ?? revenue - flow(_names.Cost), OperatingCash = flow(_names.OperatingCash),
                Capex = flow(_names.Capex), Interest = flow(_names.Interest), Assets = At(_names.Assets), Equity = At(_names.Equity), Cash = At(_names.Cash) is { } cash ? cash + (At(_names.Securities) ?? 0) : null, Debt = DebtAt(At),
                CurrentAssets = At(_names.CurrentAssets), CurrentLiabilities = At(_names.CurrentLiabilities),
                DilutedShares = Flow(_names.DilutedShares, f => f.Annual && f.Days is >= 340 and <= 380 && Near(f.End, end), "shares"),
            };
        }

        /// <summary>Lange und kurze Schulden zusammen; <c>null</c>, wenn gar nichts gemeldet ist.</summary>
        private decimal? DebtAt(Func<Metric, decimal?> at)
        {
            var parts = _names.ShortParts.Select(at).ToArray();
            var shortly = at(_names.ShortDebt) ?? (parts.All(p => p is null) ? null : parts.Sum(p => p ?? 0));
            if (at(_names.LongDebt) is { } longer) return longer + (shortly ?? 0);
            // „LongTermDebt“ enthält den kurzfristig fälligen Teil schon; dazu kommen nur Geldmarktpapiere und kurze Kredite.
            return at(_names.AllDebt) is { } total ? total + (parts[^1] ?? 0) : shortly;
        }

        private IEnumerable<Fact> All(Metric m) => m.Largest.Concat(m.Then).SelectMany(c => Facts(c, _currency));

        /// <summary>Wert der zuletzt eingereichten Meldung, die passt; spätere Berichte berichtigen frühere.</summary>
        private decimal? Flow(Metric m, Func<Fact, bool> fits, string? unit = null)
        {
            decimal? Of(string concept) => Facts(concept, unit ?? _currency).Where(fits).MaxBy(f => f.Filed)?.Value;
            return m.Largest.Select(Of).Max() ?? m.Then.Select(Of).FirstOrDefault(v => v is not null);
        }

        private Fact[] Facts(string concept, string unit)
        {
            if (_read.TryGetValue(concept, out var known)) return known;
            return _read[concept] = _taxonomy.TryGetProperty(concept, out var c) && c.GetProperty("units").TryGetProperty(unit, out var rows) ? Parse(rows) : [];
        }
    }
}

/// <summary>Liste aller Unternehmen, die an die US-Börsenaufsicht melden (<c>company_tickers.json</c>).</summary>
public sealed class SecDirectory
{
    private sealed record Entry(int Cik, string Ticker, string Title);

    private readonly Entry[] _entries;
    private readonly ILookup<string, int> _tickers, _names;

    private SecDirectory(Entry[] entries)
    {
        _entries = entries;
        _tickers = entries.ToLookup(e => Bare(e.Ticker), e => e.Cik);
        _names = entries.ToLookup(e => CompanyKey.Of(e.Title), e => e.Cik);
    }

    public int Count => _entries.Length;

    private static string Bare(string ticker) => new([.. ticker.ToUpperInvariant().Where(char.IsLetterOrDigit)]);

    public static SecDirectory Read(JsonElement root) => new([.. root.EnumerateObject().Select(p => new Entry(p.Value.GetProperty("cik_str").GetInt32(), p.Value.GetProperty("ticker").GetString()!, p.Value.GetProperty("title").GetString()!))]);

    public string Write() => JsonSerializer.Serialize(_entries);
    public static SecDirectory Parse(string json) => new(JsonSerializer.Deserialize<Entry[]>(json) ?? []);

    /// <param name="american">Das Kürzel stammt von einer US-Börse; sonst zählt nur ein eindeutiger Name, weil dasselbe Kürzel anderswo eine andere Firma meint.</param>
    public int? Find(string ticker, string name, bool american)
    {
        if (american && Bare(ticker) is { Length: > 0 } bare && _tickers[bare].Distinct().ToArray() is [var byTicker]) return byTicker;
        return CompanyKey.Of(name) is { Length: > 0 } key && _names[key].Distinct().ToArray() is [var byName] ? byName : null;
    }
}
