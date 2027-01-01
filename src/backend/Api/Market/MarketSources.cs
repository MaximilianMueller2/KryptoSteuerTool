using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using KryptoSteuer.Api.Charting;
using KryptoSteuer.Api.Bitcoin;
using KryptoSteuer.Api.Equities;
using KryptoSteuer.Api.Licensing;
using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Equities;
using KryptoSteuer.Application.Charting;
using KryptoSteuer.Application.Market;
using KryptoSteuer.Application.Risk;
using KryptoSteuer.Application.Wealth;

namespace KryptoSteuer.Api.Market;

/// <summary>Mehrere Reihen aus der Datenbank FRED der Federal Reserve Bank of St. Louis.</summary>
/// <param name="revised">Monats- und Quartalswerte werden nachträglich korrigiert und deshalb immer ganz geladen.</param>
public sealed class FredBundle(FredClient fred, string id, IReadOnlyList<string> codes, bool revised) : IMarketSource
{
    private static readonly DateOnly FirstDay = new(1999, 1, 1);

    public string Id => id;
    public string Provider => FredClient.Provider;
    public string Website => "https://fred.stlouisfed.org/";
    public IReadOnlyList<string> Series => [.. codes.Select(c => "fred-" + c)];
    public TimeSpan MaxAge => TimeSpan.FromHours(revised ? 12 : 4);

    // Auch Tageswerte werden gelegentlich nachgetragen, deshalb zwei Wochen Überschneidung.
    public async Task<IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken) =>
        (await fred.GetAsync(codes, lastKnown is { } d && !revised ? d.AddDays(-14) : FirstDay, false, cancellationToken)).ToDictionary(s => "fred-" + s.Key, s => s.Value);
}

/// <summary>Nasdaq 100 am Monatsende seit 1986 aus FRED. Als Monatswerte, weil die Tagesreihe der App erst 1999 beginnt.</summary>
public sealed class FredNasdaqMonthly(FredClient fred) : IMarketSource
{
    private const string Code = "NASDAQ100";

    public string Id => MarketIds.Nasdaq100Monthly;
    public string Provider => FredClient.Provider;
    public string Website => "https://fred.stlouisfed.org/series/NASDAQ100";
    public IReadOnlyList<string> Series => [MarketIds.Nasdaq100Monthly];
    public TimeSpan MaxAge => TimeSpan.FromHours(6);

    // Der letzte Monat läuft beim Speichern oft noch.
    public async Task<IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken) =>
        new Dictionary<string, IReadOnlyList<SeriesPoint>> { [MarketIds.Nasdaq100Monthly] = (await fred.GetAsync([Code], lastKnown?.AddMonths(-1) ?? new(1986, 1, 1), true, cancellationToken))[Code] };
}

/// <summary>Lange Reihen für das Risiko-Barometer, zurück bis in die Fünfzigerjahre. Ein Teil wird nachträglich korrigiert, deshalb kommen sie immer ganz.</summary>
public sealed class FredLong(FredClient fred, string id, IReadOnlyList<string> series) : IMarketSource
{
    private static readonly DateOnly FirstDay = new(1957, 1, 1);

    public string Id => id;
    public string Provider => FredClient.Provider;
    public string Website => "https://fred.stlouisfed.org/";
    public IReadOnlyList<string> Series => series;
    public TimeSpan MaxAge => TimeSpan.FromHours(24);

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken) =>
        (await fred.GetAsync([.. series.Select(s => s[RiskIds.Prefix.Length..])], FirstDay, false, cancellationToken)).ToDictionary(s => RiskIds.Prefix + s.Key, s => s.Value);
}

/// <summary>On-Chain-Werte von Coin Metrics Community: Bestand auf Börsen und MVRV.</summary>
public sealed class CoinMetricsOnChain(HttpClient http) : IMarketSource
{
    private static readonly (string Metric, string Series)[] Metrics = [("SplyExNtv", MarketIds.ExchangeSupply), ("CapMVRVCur", MarketIds.Mvrv)];

    public string Id => "btc-onchain";
    public string Provider => "Coin Metrics (Community)";
    public string Website => "https://coinmetrics.io/community-network-data/";
    public IReadOnlyList<string> Series => [.. Metrics.Select(m => m.Series)];
    public TimeSpan MaxAge => TimeSpan.FromHours(3);

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken)
    {
        var result = Metrics.ToDictionary(m => m.Metric, _ => new List<SeriesPoint>());
        // Die letzten Tage gelten beim Anbieter als vorläufig.
        await foreach (var row in CoinMetricsPages.ReadAsync(http, $"assets=btc&metrics={string.Join(',', Metrics.Select(m => m.Metric))}&start_time={BitcoinJson.Day(lastKnown?.AddDays(-7) ?? new(2010, 7, 18))}", cancellationToken))
            foreach (var (metric, _) in Metrics)
                if (CoinMetricsPages.Number(row, metric) is { } value) result[metric].Add(new(CoinMetricsPages.Day(row), Math.Round((decimal)value, 6)));
        return Metrics.ToDictionary(m => m.Series, m => (IReadOnlyList<SeriesPoint>)result[m.Metric]);
    }
}

/// <summary>
/// Aufrufe des englischen Wikipedia-Artikels „Bitcoin“ je Tag (Wikimedia, ohne Anmeldung, Daten unter CC0). Sie stehen für das öffentliche Interesse: Für Beiträge in sozialen Netzwerken gibt es keine
/// kostenlose Quelle mit langer Vergangenheit.
/// </summary>
public sealed class WikipediaAttention(HttpClient http, TimeProvider clock) : IMarketSource
{
    private static readonly DateOnly FirstDay = new(2015, 7, 1);

    public string Id => "wikipedia";
    public string Provider => "Wikimedia (CC0)";
    public string Website => "https://pageviews.wmcloud.org/?project=en.wikipedia.org&pages=Bitcoin";
    public IReadOnlyList<string> Series => [MarketIds.Attention];
    public TimeSpan MaxAge => TimeSpan.FromHours(6);

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken)
    {
        static string Stamp(DateOnly day) => day.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        var url = $"/api/rest_v1/metrics/pageviews/per-article/en.wikipedia/all-access/user/Bitcoin/daily/{Stamp(lastKnown?.AddDays(-7) ?? FirstDay)}/{Stamp(DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime))}";
        using var doc = JsonDocument.Parse(await http.GetStringAsync(url, cancellationToken));
        return new Dictionary<string, IReadOnlyList<SeriesPoint>>
        {
            [MarketIds.Attention] = [.. doc.RootElement.GetProperty("items").EnumerateArray().Select(i =>
                new SeriesPoint(DateOnly.ParseExact(i.GetProperty("timestamp").GetString()![..8], "yyyyMMdd", CultureInfo.InvariantCulture), i.GetProperty("views").GetDecimal()))],
        };
    }
}

/// <summary>
/// Zahl der Bitcoin-Adressen je Größenklasse und ihr Bestand von Bitview, einem offenen Projekt, das die ganze Blockchain auswertet (ohne Anmeldung, Daten unter CC BY 4.0).
/// </summary>
public sealed class BitviewAddresses(HttpClient http) : IMarketSource
{
    /// <summary>Der Dienst begrenzt die Größe einer Antwort.</summary>
    private const int ChunkDays = 1000;
    private static readonly DateOnly Zero = new(2009, 1, 1), FirstDay = new(2010, 7, 18);

    /// <summary>Unsere Reihen als Summe der Reihen von Bitview.</summary>
    private static readonly (string Series, string[] Parts)[] Sums =
    [
        .. HolderClasses.All.Select(c => (HolderClasses.Count(c.From), (string[])[c.From == 10_000 ? "balance_over_10k_btc_address_count" : $"balance_{c.Source[0]}_address_count"])),
        .. HolderClasses.All.Select(c => (HolderClasses.Supply(c.From), c.Source.Select(s => $"balance_{s}_supply").ToArray())),
        (MarketIds.Addresses, ["funded_address_count"]),
    ];

    private static readonly string[] Names = [.. Sums.SelectMany(s => s.Parts)];

    public string Id => "btc-addresses";
    public string Provider => "Bitview (CC BY 4.0)";
    public string Website => "https://bitview.space/";
    public IReadOnlyList<string> Series => [.. Sums.Select(s => s.Series), MarketIds.WhaleSupply, MarketIds.SmallSupply];
    public TimeSpan MaxAge => TimeSpan.FromHours(3);

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken)
    {
        var result = Series.ToDictionary(s => s, _ => new List<SeriesPoint>());
        for (var start = (lastKnown?.AddDays(-7) ?? FirstDay).DayNumber - Zero.DayNumber; ; start += ChunkDays)
        {
            var csv = await http.GetStringAsync($"/api/series/bulk?series=date,{string.Join(',', Names)}&index=day1&start={start}&end={start + ChunkDays}&format=csv", cancellationToken);
            var rows = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(r => r.Split(',')).ToArray();
            if (rows.Length == 0 || !rows[0].SequenceEqual(Names.Prepend("date"))) throw new FormatException("Unerwartete Antwort von Bitview.");
            // Frühe Tage ohne Werte sind leer; sie zählen nicht als 0.
            foreach (var row in rows.Skip(1).Where(r => r.Length == Names.Length + 1 && r.All(c => c != "")))
            {
                var day = DateOnly.ParseExact(row[0], "yyyy-MM-dd", CultureInfo.InvariantCulture);
                var column = 1;
                decimal whales = 0, small = 0;
                foreach (var (series, parts) in Sums)
                {
                    var value = 0m;
                    foreach (var _ in parts) value += decimal.Parse(row[column++], NumberStyles.Float, CultureInfo.InvariantCulture);
                    result[series].Add(new(day, Math.Round(value)));
                    if (HolderClasses.Supply(10_000) == series || HolderClasses.Supply(1_000) == series) whales += value;
                    if (HolderClasses.All.Any(c => c.From < 1 && HolderClasses.Supply(c.From) == series)) small += value;
                }

                result[MarketIds.WhaleSupply].Add(new(day, Math.Round(whales)));
                result[MarketIds.SmallSupply].Add(new(day, Math.Round(small)));
            }

            if (rows.Length <= ChunkDays) break;
        }

        return result.ToDictionary(r => r.Key, r => (IReadOnlyList<SeriesPoint>)r.Value);
    }
}

/// <summary>Kennzahlen zum Verhalten von Minern und langjährigen Haltern, von Bitview aus der Blockchain berechnet; Grundlage der klaren Signale (<see cref="ClearSignals"/>).</summary>
public sealed class BitviewSignals(HttpClient http) : IMarketSource
{
    private static readonly DateOnly Zero = new(2009, 1, 1), FirstDay = new(2010, 7, 18);
    private static readonly (string Series, string Column)[] Columns =
        [(MarketIds.Puell, "puell_multiple"), (MarketIds.HolderSopr, "lth_sopr_1m"), (MarketIds.SellerExhaustion, "seller_exhaustion"), (MarketIds.Rhodl, "rhodl_ratio")];

    public string Id => "btc-signals";
    public string Provider => "Bitview (CC BY 4.0)";
    public string Website => "https://bitview.space/";
    public IReadOnlyList<string> Series => [.. Columns.Select(c => c.Series)];
    public TimeSpan MaxAge => TimeSpan.FromHours(3);

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken)
    {
        var names = Columns.Select(c => c.Column).Prepend("date").ToArray();
        var start = (lastKnown?.AddDays(-7) ?? FirstDay).DayNumber - Zero.DayNumber;
        var rows = (await http.GetStringAsync($"/api/series/bulk?series={string.Join(',', names)}&index=day1&start={start}&format=csv", cancellationToken))
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(r => r.Split(',')).ToArray();
        if (rows.Length == 0 || !rows[0].SequenceEqual(names)) throw new FormatException("Unerwartete Antwort von Bitview.");
        // Die Reihen beginnen verschieden früh; leere Felder zählen nicht als 0.
        return Columns.Select((c, i) => (c.Series, Points: rows.Skip(1).Where(r => r.Length == names.Length && r[i + 1] != "")
            .Select(r => new SeriesPoint(DateOnly.ParseExact(r[0], "yyyy-MM-dd", CultureInfo.InvariantCulture), decimal.Parse(r[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture))).ToArray()))
            .ToDictionary(c => c.Series, c => (IReadOnlyList<SeriesPoint>)c.Points);
    }
}

/// <summary>Marktwerte großer Altcoins und von Bitcoin seit 2014, verdichtet zum Vorsprung der Altcoins in 90 Tagen (<see cref="AltcoinMarket.Rotation"/>).</summary>
public sealed class CoinMetricsRotation(HttpClient http) : IMarketSource
{
    private static readonly DateOnly FirstDay = new(2014, 1, 1);

    public string Id => "altcoin-rotation";
    public string Provider => "Coin Metrics (Community)";
    public string Website => "https://coinmetrics.io/community-network-data/";
    public IReadOnlyList<string> Series => [MarketIds.Rotation];
    public TimeSpan MaxAge => TimeSpan.FromHours(6);

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken)
    {
        var from = lastKnown?.AddDays(-7) ?? FirstDay;
        var rows = new List<AssetDay>();
        await foreach (var row in CoinMetricsPages.ReadAsync(http,
            $"assets=btc,{string.Join(',', AltcoinMarket.Established)}&metrics=CapMrktCurUSD&ignore_unsupported_errors=true&ignore_forbidden_errors=true&start_time={BitcoinJson.Day(from.AddDays(-AltcoinMarket.Window - 1))}", cancellationToken))
            if (CoinMetricsPages.Number(row, "CapMrktCurUSD") is > 0 and var cap) rows.Add(new(row.GetProperty("asset").GetString()!, CoinMetricsPages.Day(row), cap, null));
        return new Dictionary<string, IReadOnlyList<SeriesPoint>> { [MarketIds.Rotation] = AltcoinMarket.Rotation(rows, from) };
    }
}

/// <summary>Marktwerte und Kurse der größten Coins von Coin Metrics, verdichtet zu Dominanz und Altcoin-Season-Index. Einzelne Coins werden nicht gespeichert.</summary>
public sealed class CoinMetricsAltcoins(HttpClient http) : IMarketSource
{
    private const int ChunkSize = 25;

    /// <summary>Vorher liefert die Quelle keine geschätzten Marktwerte.</summary>
    private static readonly DateOnly FirstDay = new(2019, 7, 1);

    public string Id => "altcoins";
    public string Provider => "Coin Metrics (Community)";
    public string Website => "https://coinmetrics.io/community-network-data/";
    public IReadOnlyList<string> Series => [MarketIds.DominanceBitcoin, MarketIds.DominanceEther, MarketIds.DominanceStable, MarketIds.AltcoinSeason, MarketIds.OgReturn, MarketIds.AltReturn];
    public TimeSpan MaxAge => TimeSpan.FromHours(6);

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken)
    {
        var from = lastKnown?.AddDays(-7) ?? FirstDay;
        var rows = new List<AssetDay>();
        foreach (var chunk in AltcoinMarket.Coins.Concat(AltcoinMarket.Stable).Chunk(ChunkSize))
            // Unbekannte Coins überspringt die Quelle, statt die ganze Anfrage abzulehnen.
            await foreach (var row in CoinMetricsPages.ReadAsync(http,
                $"assets={string.Join(',', chunk)}&metrics=CapMrktEstUSD,PriceUSD&ignore_unsupported_errors=true&ignore_forbidden_errors=true&start_time={BitcoinJson.Day(from.AddDays(-AltcoinMarket.Window))}", cancellationToken))
                if (CoinMetricsPages.Number(row, "CapMrktEstUSD") is > 0 and var cap) rows.Add(new(row.GetProperty("asset").GetString()!, CoinMetricsPages.Day(row), cap, CoinMetricsPages.Number(row, "PriceUSD")));
        return AltcoinMarket.Calculate(rows, from);
    }
}

/// <summary>Tageskurse der OG-Coins und der großen neueren Coins, damit jeder einzeln neben seinem Markt steht.</summary>
public sealed class CoinMetricsCoins(HttpClient http) : IMarketSource
{
    private static readonly DateOnly FirstDay = new(2019, 7, 1);
    private static readonly string[] Assets = [.. AltcoinMarket.Established, .. AltcoinMarket.Newer];

    public string Id => "coin-prices";
    public string Provider => "Coin Metrics (Community)";
    public string Website => "https://coinmetrics.io/community-network-data/";
    public IReadOnlyList<string> Series => [.. Assets.Select(MarketIds.CoinPrice)];
    public TimeSpan MaxAge => TimeSpan.FromHours(6);

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken)
    {
        var result = Assets.ToDictionary(a => a, _ => new List<SeriesPoint>());
        await foreach (var row in CoinMetricsPages.ReadAsync(http,
            $"assets={string.Join(',', Assets)}&metrics=PriceUSD&ignore_unsupported_errors=true&ignore_forbidden_errors=true&start_time={BitcoinJson.Day(lastKnown?.AddDays(-7) ?? FirstDay)}", cancellationToken))
            if (CoinMetricsPages.Number(row, "PriceUSD") is > 0 and var price) result[row.GetProperty("asset").GetString()!].Add(new(CoinMetricsPages.Day(row), (decimal)price));
        return result.ToDictionary(r => MarketIds.CoinPrice(r.Key), r => (IReadOnlyList<SeriesPoint>)r.Value);
    }
}

/// <summary>Fondsdaten von iShares (BlackRock): Wert je Anteil und umlaufende Anteile je Tag, beim Bitcoin-Fonds auch der aktuelle Bestand in BTC. Amtliche Excel-Datei der Fondsseite.</summary>
public sealed class IsharesFund(HttpClient http, string id, int portfolio, string page, string? navSeries, string? sharesSeries = null, string? bitcoinSeries = null, string? totalSeries = null) : IFundSource
{
    public string Id => id;
    public FundReport? Report { get; private set; }
    public string Provider => "iShares (BlackRock)";
    public string Website => page;
    public IReadOnlyList<string> Series => [.. new[] { navSeries, sharesSeries, bitcoinSeries, totalSeries }.OfType<string>()];
    public TimeSpan MaxAge => TimeSpan.FromHours(6);

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken)
    {
        // Die Datei enthält immer die ganze Historie; gespeichert wird nur, was fehlt.
        await using var stream = await http.GetStreamAsync("/varnish-api/blk-one01-product-data/product-data/api/v1/get-fund-document?appType=PRODUCT_PAGE&appSubType=ISHARES&targetSite=us-ishares"
            + $"&locale=en_US&component=fundDownload&userType=individual&portfolioId={portfolio}", cancellationToken);
        var sheets = await IsharesWorkbook.ReadAsync(stream, cancellationToken);
        if (totalSeries is not null) Report = ReportOf(id, sheets);
        return Parse(sheets, lastKnown?.AddDays(-7) ?? DateOnly.MinValue);
    }

    private Dictionary<string, IReadOnlyList<SeriesPoint>> Parse(IReadOnlyDictionary<string, List<string[]>> sheets, DateOnly from)
    {
        var rows = sheets["Historical"];
        int Column(string name) => Array.IndexOf(rows[0], name) is >= 0 and var i ? i : throw new FormatException($"Spalte „{name}“ fehlt in der iShares-Datei.");
        int day = Column("As Of"), nav = Column("NAV per Share"), shares = Column("Shares Outstanding"), paid = Column("Ex-Dividends");
        IReadOnlyList<SeriesPoint> Read(int column) => [.. rows.Skip(1).Where(r => r.Length > column && IsharesWorkbook.Number(r[column]) is not null)
            .Select(r => new SeriesPoint(IsharesWorkbook.Day(r[day]), IsharesWorkbook.Number(r[column])!.Value)).Where(p => p.Day >= from).OrderBy(p => p.Day)];
        var result = new Dictionary<string, IReadOnlyList<SeriesPoint>>();
        if (navSeries is not null) result[navSeries] = Read(nav);
        if (totalSeries is not null)
            result[totalSeries] = [.. FundReturns.Total(rows.Skip(1).Where(r => r.Length > nav && IsharesWorkbook.Number(r[nav]) is > 0)
                .Select(r => new FundDay(IsharesWorkbook.Day(r[day]), IsharesWorkbook.Number(r[nav])!.Value, r.Length > paid ? IsharesWorkbook.Number(r[paid]) ?? 0 : 0))).Where(p => p.Day >= from)];
        if (sharesSeries is not null) result[sharesSeries] = Read(shares);
        if (bitcoinSeries is not null)
        {
            var holdings = sheets["Holdings"];
            var header = holdings.First(r => r.Contains("Ticker"));
            var asOf = holdings.First(r => r is ["Fund Holdings as of", _])[1];
            var bitcoin = holdings.First(r => r.Length == header.Length && r[Array.IndexOf(header, "Ticker")] == "BTC");
            result[bitcoinSeries] = [new(IsharesWorkbook.Day(asOf), Math.Round(IsharesWorkbook.Number(bitcoin[Array.IndexOf(header, "Quantity")]) ?? throw new FormatException("Bestand fehlt."), 4))];
        }

        return result;
    }

    /// <summary>Aktien des Fonds; <c>null</c>, wenn die Tabelle fehlt oder anders aufgebaut ist. Der Kurs hängt nicht davon ab.</summary>
    public static FundReport? ReportOf(string id, IReadOnlyDictionary<string, List<string[]>> sheets)
    {
        if (!sheets.TryGetValue("Holdings", out var rows) || rows.FindIndex(r => r.Contains("Ticker")) is not (>= 0 and var top) || rows.FirstOrDefault(r => r is ["Fund Holdings as of", _]) is not { } asOf) return null;
        // Die Datei zum S&P 500 nennt den Anteil anders als alle übrigen.
        var weight = rows[top].Contains("Weight (%)") ? "Weight (%)" : "Market Weight";
        var columns = new[] { "Ticker", "Name", "Sector", "Asset Class", "Location", weight, "Price" }.Select(name => Array.IndexOf(rows[top], name)).ToArray();
        if (columns.Contains(-1)) return null;
        var holdings = rows.Skip(top + 1).Where(r => r.Length > columns.Max() && r[columns[3]] == "Equity" && IsharesWorkbook.Number(r[columns[5]]) is > 0)
            .Select(r => new FundHolding(r[columns[0]], r[columns[1]], r[columns[2]], r[columns[4]], IsharesWorkbook.Number(r[columns[5]])!.Value, IsharesWorkbook.Number(r[columns[6]]))).OrderByDescending(h => h.Weight).ToArray();
        return holdings.Length == 0 ? null : new(id, IsharesWorkbook.Day(asOf[1]), holdings);
    }
}

/// <summary>Liest die Tabellen einer „XML-Kalkulationstabelle 2003“ (Format der iShares-Downloads).</summary>
internal static partial class IsharesWorkbook
{
    [GeneratedRegex(@"&(?!(?:[a-z]+|#\d+|#x[0-9a-f]+);)", RegexOptions.IgnoreCase)]
    private static partial Regex BareAmpersand();

    private const string Namespace = "urn:schemas-microsoft-com:office:spreadsheet";
    private static readonly string[] DayFormats = ["MMM dd, yyyy", "MMM d, yyyy"];

    public static async Task<IReadOnlyDictionary<string, List<string[]>>> ReadAsync(Stream stream, CancellationToken cancellationToken)
    {
        // Die Datei ist kein sauberes XML: Sie beginnt mitunter mit zwei Bytemarken und enthält nackte &-Zeichen in Adressen und Fußnoten.
        using var text = new StreamReader(stream);
        var content = BareAmpersand().Replace((await text.ReadToEndAsync(cancellationToken)).TrimStart('\uFEFF', '\u200B', ' ', '\r', '\n'), "&amp;");
        using var reader = XmlReader.Create(new StringReader(content), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
        var sheets = new Dictionary<string, List<string[]>>();
        List<string[]> rows = [];
        List<string> cells = [];
        while (reader.Read())
        {
            if (reader is { NodeType: XmlNodeType.EndElement, LocalName: "Row" }) rows.Add([.. cells]);
            if (reader.NodeType != XmlNodeType.Element) continue;
            if (reader.LocalName == "Worksheet") sheets[reader.GetAttribute("Name", Namespace) ?? ""] = rows = [];
            else if (reader.LocalName == "Row") cells = [];
            else if (reader.LocalName == "Cell") cells.Add("");
            else if (reader.LocalName == "Data" && cells.Count > 0 && !reader.IsEmptyElement && reader.Read() && reader.NodeType == XmlNodeType.Text) cells[^1] = reader.Value.Trim();
        }

        return sheets;
    }

    public static decimal? Number(string text) => decimal.TryParse(text, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var v) ? v : null;
    public static DateOnly Day(string text) => DateOnly.ParseExact(text, DayFormats, CultureInfo.InvariantCulture);
}

/// <summary>Unternehmen mit Bitcoin in der Bilanz, CoinGecko (ohne Anmeldung).</summary>
public sealed class CoinGeckoTreasuries(HttpClient http) : ITreasurySource
{
    private const int Top = 10;

    public string Provider => "CoinGecko";
    public string Website => "https://www.coingecko.com/en/treasuries/bitcoin";

    public async Task<TreasuryList> GetAsync(CancellationToken cancellationToken)
    {
        using var doc = JsonDocument.Parse(await http.GetStringAsync("/api/v3/companies/public_treasury/bitcoin", cancellationToken));
        var root = doc.RootElement;
        return new(root.GetProperty("total_holdings").GetDouble(), [.. root.GetProperty("companies").EnumerateArray()
            .Select(c => new TreasuryHolder(c.GetProperty("name").GetString() ?? "", c.TryGetProperty("country", out var land) ? land.GetString() ?? "" : "", c.GetProperty("total_holdings").GetDouble()))
            .OrderByDescending(c => c.Bitcoin).Take(Top)]);
    }
}

/// <summary>Schlagzeilen aus der offenen Nachrichtendatenbank GDELT. Erlaubt ist eine Anfrage je fünf Sekunden; die App stellt höchstens eine je Stunde.</summary>
public sealed class GdeltNews(HttpClient http) : INewsSource
{
    private const string Query = "(bitcoin OR \"federal reserve\" OR \"stock market\" OR recession) sourcelang:english";
    private const int Shown = 12;

    public string Provider => "GDELT Project";
    public string Website => "https://www.gdeltproject.org/";

    public async Task<IReadOnlyList<NewsItem>> GetAsync(CancellationToken cancellationToken)
    {
        using var doc = JsonDocument.Parse(await http.GetStringAsync($"/api/v2/doc/doc?query={Uri.EscapeDataString(Query)}&mode=artlist&maxrecords=75&timespan=2d&sort=hybridrel&format=json", cancellationToken));
        if (!doc.RootElement.TryGetProperty("articles", out var articles)) return [];
        // Dieselbe Agenturmeldung steht oft auf vielen Seiten; Links werden nur mit http(s) übernommen.
        return [.. articles.EnumerateArray()
            .Select(a => new NewsItem(string.Join(' ', a.GetProperty("title").GetString()!.Split(' ', StringSplitOptions.RemoveEmptyEntries)), a.GetProperty("url").GetString()!, a.GetProperty("domain").GetString()!,
                DateTimeOffset.ParseExact(a.GetProperty("seendate").GetString()!, "yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal)))
            .Where(n => n.Url.StartsWith("https://", StringComparison.Ordinal) || n.Url.StartsWith("http://", StringComparison.Ordinal))
            .DistinctBy(n => n.Title.ToUpperInvariant()).DistinctBy(n => n.Source).Take(Shown).OrderByDescending(n => n.AtUtc)];
    }
}

internal static class CoinMetricsPages
{
    public static async IAsyncEnumerable<JsonElement> ReadAsync(HttpClient http, string query, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var url = $"/v4/timeseries/asset-metrics?{query}&frequency=1d&page_size=10000";
        for (string? next = url; next is not null;)
        {
            using var doc = JsonDocument.Parse(await http.GetStringAsync(next, cancellationToken));
            foreach (var row in doc.RootElement.GetProperty("data").EnumerateArray()) yield return row;
            next = doc.RootElement.TryGetProperty("next_page_token", out var t) && t.GetString() is { } token ? $"{url}&next_page_token={Uri.EscapeDataString(token)}" : null;
        }
    }

    public static DateOnly Day(JsonElement row) => DateOnly.ParseExact(row.GetProperty("time").GetString()![..10], "yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static double? Number(JsonElement row, string metric) =>
        row.TryGetProperty(metric, out var v) && v.ValueKind == JsonValueKind.String ? double.Parse(v.GetString()!, CultureInfo.InvariantCulture) : null;
}

public static class MarketSourceExtensions
{
    private static readonly (string Name, string Setting, string Url, int Seconds)[] Hosts =
    [
        ("market-coinmetrics", "CoinMetricsUrl", "https://community-api.coinmetrics.io", 60),
        ("market-bitview", "BitviewUrl", "https://bitview.space", 60),
        ("market-ishares", "IsharesUrl", "https://www.ishares.com", 60),
        ("market-coingecko", "CoinGeckoUrl", "https://api.coingecko.com", 20),
        ("market-wikimedia", "WikimediaUrl", "https://wikimedia.org", 30),
        (AssetLivePrices.ClientName, "OkxUrl", "https://www.okx.com", 15),
        ("market-gpr", "GprUrl", "https://www.matteoiacoviello.com", 60),
        ("market-fed", "FedUrl", "https://www.federalreserve.gov", 60),
        ("market-ecb", "EcbUrl", "https://data-api.ecb.europa.eu", 120),
        ("market-treasury", "TreasuryUrl", "https://api.fiscaldata.treasury.gov", 60),
        ("market-worldbank", "WorldBankUrl", "https://www.worldbank.org", 60),
        ("market-cftc", "CftcUrl", "https://publicreporting.cftc.gov", 60),
        ("market-gdelt", "GdeltUrl", "https://api.gdeltproject.org", 60),
        ("market-oecd", "OecdUrl", "https://sdmx.oecd.org", 120),
        ("market-eia", "EiaUrl", "https://www.eia.gov", 60),
        ("market-usda", "UsdaUrl", "https://apps.fas.usda.gov", 45),
        (SecClient.DataClient, "SecDataUrl", "https://data.sec.gov", 60),
        (SecClient.FilesClient, "SecFilesUrl", "https://www.sec.gov", 60),
    ];

    private static readonly (string Id, string[] Codes, bool Revised)[] Fred =
    [
        ("fred-quarterly", ["A191RL1Q225SBEA", "GFDEGDQ188S"], true),
        ("fred-monthly", ["CPIAUCSL", "UNRATE", "RECPROUSM156N", "USALOLITOAASTSAM", "USREC", "M2SL"], true),
        ("fred-daily", ["T10Y2Y", "DGS10", "DFII10", "WALCL", "WTREGEN", "RRPONTSYD", "DTWEXBGS", "VIXCLS", "NASDAQ100", "DCOILBRENTEU", "DHHNGSP"], false),
        ("fred-volatility", ["GVZCLS", "OVXCLS"], false),
        // Taiwan-Dollar je US-Dollar, für den die EZB keinen Kurs nennt.
        ("fred-taiwan", ["DEXTAUS"], false),
        // Weltmarktpreise des Internationalen Währungsfonds, eigenes Bündel, damit eine Störung die übrigen Monatswerte nicht aufhält.
        ("fred-commodities", AssetCatalog.Commodities.Where(a => a.Monthly).Select(a => a.Series["fred-".Length..]).ToArray(), true),
    ];

    /// <summary>Fonds, die für einen Aktienmarkt stehen; die Nummer ist die des Fonds bei iShares.</summary>
    private static readonly (string Id, int Portfolio)[] Countries =
    [
        ("iev", 239736), ("ewg", 239650), ("eem", 239637), ("iwm", 239710), ("ewc", 239615), ("ewq", 239648), ("ewu", 239690), ("ewl", 239685), ("ewn", 239671), ("ewi", 239664), ("ewp", 239683), ("ewd", 239684),
        ("ewj", 239665), ("mchi", 239619), ("inda", 239659), ("ewt", 239686), ("ewy", 239681), ("ewh", 239657), ("ewa", 239607), ("ewz", 239612), ("eww", 239670), ("eza", 239680),
        ("ijh", 239763), ("eden", 239621), ("ewk", 239610), ("efnl", 239647), ("eis", 239663), ("ews", 239678), ("ksa", 271542),
    ];

    /// <summary>Fonds, die nur ihre Zusammensetzung beisteuern: Nasdaq 100 und Euroraum; beim Weltindex samt Schwellenländern zählt auch der Verlauf.</summary>
    private static readonly (string Id, int Portfolio)[] Indexes = [(FundIndexes.AllWorld, 239600), (FundIndexes.Nasdaq, 351653), (FundIndexes.Eurozone, 239644)];

    /// <summary>Fonds auf Rohstoffe.</summary>
    private static readonly (string Id, int Portfolio, string Series)[] Trusts = [("iau", 239561, MarketIds.GoldTrust), ("slv", 239855, MarketIds.SilverTrust), ("gsg", 239757, MarketIds.GoodsTrust)];

    public static IEnumerable<string> ClientNames => Hosts.Select(h => h.Name);

    /// <summary>Adressen lassen sich über <c>Market:{Name}</c> ändern, z. B. <c>Market:FredUrl</c>.</summary>
    public static IServiceCollection AddMarketSources(this IServiceCollection services)
    {
        foreach (var (name, setting, url, seconds) in Hosts)
            services.AddHttpClient(name, (sp, client) =>
            {
                var configured = sp.GetRequiredService<IConfiguration>()[$"Market:{setting}"];
                client.BaseAddress = new Uri(string.IsNullOrWhiteSpace(configured) ? url : configured);
                client.Timeout = TimeSpan.FromSeconds(seconds);
                // Manche lehnen Anfragen ohne Kennung ab. Sie nennt weder die App noch ihren Nutzer.
                if (name is "market-coingecko" or "market-wikimedia") client.DefaultRequestHeaders.UserAgent.ParseAdd("private-dashboard/1.0");
                if (name is "market-treasury" or "market-eia") client.DefaultRequestHeaders.UserAgent.ParseAdd("dotnet-httpclient/10.0");
            }).AddLicenceGate(url);

        static HttpClient Client(IServiceProvider sp, string name) => sp.GetRequiredService<IHttpClientFactory>().CreateClient(name);
        foreach (var (id, codes, revised) in Fred) services.AddScoped<IMarketSource>(sp => new FredBundle(sp.GetRequiredService<FredClient>(), id, codes, revised));
        // Zwei Bündel: Was die Zahl bestimmt, soll nicht an den übrigen Reihen hängen.
        services.AddScoped<IMarketSource>(sp => new FredLong(sp.GetRequiredService<FredClient>(), "risk-core", RiskIds.Core));
        services.AddScoped<IMarketSource>(sp => new FredLong(sp.GetRequiredService<FredClient>(), "risk-context", RiskIds.Context));
        services.AddScoped<IMarketSource>(sp => new FredLong(sp.GetRequiredService<FredClient>(), "risk-watch", RiskIds.Watch));
        // Tageswerte sind groß und stehen für sich.
        services.AddScoped<IMarketSource>(sp => new FredLong(sp.GetRequiredService<FredClient>(), "risk-daily", RiskIds.Daily));
        services.AddScoped<IMarketSource>(sp => new EcbStress(Client(sp, "market-ecb")));
        services.AddScoped<IMarketSource>(sp => new TreasuryAuctions(Client(sp, "market-treasury")));
        services.AddScoped<IMarketSource>(sp => new FredLong(sp.GetRequiredService<FredClient>(), "us-profits", [FactorIds.Profits]));
        services.AddScoped<IMarketSource>(sp => new WorldBankPrices(Client(sp, "market-worldbank"), sp.GetRequiredService<IConfiguration>()["Market:WorldBankFileUrl"]));
        services.AddScoped<IMarketSource>(sp => new FuturesPositions(Client(sp, "market-cftc")));
        services.AddScoped<IMarketSource>(sp => new OecdCountries(Client(sp, "market-oecd")));
        services.AddScoped<IMarketSource>(sp => new EnergyStocks(Client(sp, "market-eia")));
        services.AddScoped<IMarketSource>(sp => new GasStorage(Client(sp, "market-eia")));
        services.AddScoped<IMarketSource>(sp => new CropReserves(Client(sp, "market-usda")));
        services.AddScoped<IMarketSource>(sp => new GeopoliticalRisk(Client(sp, "market-gpr")));
        services.AddScoped<IMarketSource>(sp => new ExcessBondPremium(Client(sp, "market-fed")));
        services.AddScoped<IMarketSource>(sp => new CoinMetricsOnChain(Client(sp, "market-coinmetrics")));
        services.AddScoped<IMarketSource>(sp => new BitviewAddresses(Client(sp, "market-bitview")));
        services.AddScoped<IMarketSource>(sp => new BitviewSignals(Client(sp, "market-bitview")));
        services.AddScoped<IMarketSource>(sp => new CoinMetricsRotation(Client(sp, "market-coinmetrics")));
        services.AddScoped<IMarketSource>(sp => new WikipediaAttention(Client(sp, "market-wikimedia"), sp.GetRequiredService<TimeProvider>()));
        services.AddScoped<IMarketSource>(sp => new CoinMetricsAltcoins(Client(sp, "market-coinmetrics")));
        void Fund(string id, int portfolio, string? nav, string? shares = null, string? bitcoin = null, string? total = null) =>
            services.AddScoped<IMarketSource>(sp => new IsharesFund(Client(sp, "market-ishares"), id, portfolio, $"https://www.ishares.com/us/products/{portfolio}/", nav, shares, bitcoin, total));
        Fund("ibit", 333011, MarketIds.IbitNav, MarketIds.IbitShares, MarketIds.IbitBitcoin);
        Fund("urth", 239696, MarketIds.WorldEtf, total: MarketIds.Fund("urth"));
        Fund("iyw", 239522, MarketIds.TechEtf);
        Fund("ivv", 239726, MarketIds.LargeCapEtf, total: MarketIds.Fund("ivv"));
        foreach (var (id, portfolio) in Countries) Fund(id, portfolio, FactorIds.FundValue(id), total: MarketIds.Fund(id));
        foreach (var (id, portfolio) in Indexes) Fund(id, portfolio, null, total: MarketIds.Fund(id));
        services.AddScoped<EcbSheet>();
        foreach (var (id, portfolio, currency) in IsharesIndex.All) services.AddScoped<IMarketSource>(sp => new IsharesIndex(Client(sp, "market-ishares"), sp.GetRequiredService<EcbSheet>(), id, portfolio, currency));
        foreach (var (id, portfolio, series) in Trusts) Fund(id, portfolio, series);
        services.AddScoped<IMarketSource>(sp => new EcbDollar(sp.GetRequiredService<KryptoSteuer.Application.Prices.IEcbRateSource>()));
        services.AddScoped<IMarketSource>(sp => new OkxContracts(Client(sp, AssetLivePrices.ClientName)));
        services.AddSingleton<AssetLivePrices>();
        services.AddSingleton<SecClient>();
        services.AddSingleton<ISecSource>(sp => sp.GetRequiredService<SecClient>());
        services.AddSingleton<EquityState>();
        services.AddScoped<IContractCandles>(sp => new OkxCandles(Client(sp, AssetLivePrices.ClientName), sp.GetRequiredService<TimeProvider>()));
        services.AddScoped<IStockCandles>(sp => new OkxStocks(Client(sp, AssetLivePrices.ClientName), sp.GetRequiredService<IEquityStore>(), sp.GetRequiredService<TimeProvider>()));
        services.AddScoped<EquityService>();
        services.AddScoped<AssetHistoryService>();
        services.AddScoped<IMarketSource>(sp => new CoinMetricsCoins(Client(sp, "market-coinmetrics")));
        services.AddScoped<IMarketSource>(sp => new FredNasdaqMonthly(sp.GetRequiredService<FredClient>()));
        services.AddScoped<ITreasurySource>(sp => new CoinGeckoTreasuries(Client(sp, "market-coingecko")));
        services.AddSingleton<KryptoSteuer.Application.Coins.ICoinFactSource, CoinGeckoFacts>();
        services.AddScoped<INewsSource>(sp => new GdeltNews(Client(sp, "market-gdelt")));
        return services;
    }
}
