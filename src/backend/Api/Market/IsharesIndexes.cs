using System.Globalization;
using System.Text.Json;
using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;
using KryptoSteuer.Application.Prices;

namespace KryptoSteuer.Api.Market;

/// <summary>Referenzkurse der EZB für einen Ladevorgang; mehrere Quellen teilen sich einen Abruf.</summary>
public sealed class EcbSheet(IEcbRateSource ecb)
{
    private readonly Lock _gate = new();
    private Task<string>? _csv;

    /// <returns>Einheiten der Währung je Euro, nach Tag sortiert.</returns>
    public async Task<IReadOnlyList<SeriesPoint>> PerEuroAsync(string currency, CancellationToken cancellationToken)
    {
        Task<string> csv;
        lock (_gate) csv = _csv ??= ecb.FetchCsvAsync(cancellationToken);
        return [.. EcbRates.Parse(await csv, currency).Select(r => new SeriesPoint(r.Date, r.PerEur)).OrderBy(p => p.Day)];
    }
}

/// <summary>
/// Bekannte Indizes, für die es keine freie amtliche Reihe gibt, gemessen am deutschen Fonds von iShares, der genau diesen Index abbildet: Tageswerte mit wieder angelegten Ausschüttungen und die Aktien darin.
/// Die Kurven laufen in der Währung des Fonds und werden wie alle Reihen in US-Dollar gespeichert.
/// </summary>
public sealed class IsharesIndex(HttpClient http, EcbSheet ecb, string id, int portfolio, string currency) : IFundSource
{
    /// <summary>Nummer des Fonds bei iShares Deutschland und seine Währung.</summary>
    public static readonly IReadOnlyList<(string Id, int Portfolio, string Currency)> All =
    [
        ("dow", 251770, "USD"), ("stoxx600", 251931, "EUR"), ("eurostoxx50", 251783, "EUR"), ("dax", 251464, "EUR"), ("mdax", 251845, "EUR"), ("tecdax", 251975, "EUR"), ("ftse100", 251795, "GBP"), ("ftse250", 251796, "GBP"),
        ("atx", 251713, "EUR"), ("nikkei", 251898, "JPY"),
    ];

    /// <summary>Die Seite nennt Branchen und Länder deutsch, alle übrigen Fondsdateien englisch.</summary>
    private static readonly Dictionary<string, string> Sectors = new()
    {
        ["Finanzwesen"] = "Financials", ["Industrie"] = "Industrials", ["Zyklische Konsumgüter"] = "Consumer Discretionary", ["Nichtzyklische Konsumgüter"] = "Consumer Staples", ["IT"] = "Information Technology", ["Materialien"] = "Materials",
        ["Gesundheitsversorgung"] = "Health Care", ["Kommunikation"] = "Communication", ["Immobilien"] = "Real Estate", ["Versorger"] = "Utilities", ["Energie"] = "Energy",
    };

    private static readonly Dictionary<string, string> Locations = new()
    {
        ["Vereinigtes Königreich"] = "United Kingdom", ["Vereinigte Staaten"] = "United States", ["Deutschland"] = "Germany", ["Frankreich"] = "France", ["Schweiz"] = "Switzerland", ["Schweden"] = "Sweden", ["Italien"] = "Italy",
        ["Niederlande"] = "Netherlands", ["Spanien"] = "Spain", ["Österreich"] = "Austria", ["Dänemark"] = "Denmark", ["Norwegen"] = "Norway", ["Finnland"] = "Finland", ["Belgien"] = "Belgium", ["Polen"] = "Poland",
        ["Griechenland"] = "Greece", ["Irland"] = "Ireland",
    };

    public string Id => id;
    public FundReport? Report { get; private set; }
    public string Provider => "iShares (BlackRock)";
    public string Website => $"https://www.ishares.com/de/privatanleger/de/produkte/{portfolio}/";
    public IReadOnlyList<string> Series => [MarketIds.Index(id)];
    public TimeSpan MaxAge => TimeSpan.FromHours(6);

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken)
    {
        var usd = await ecb.PerEuroAsync("USD", cancellationToken);
        var own = currency switch { "USD" => usd, "EUR" => [.. usd.Select(p => p with { Value = 1 })], _ => await ecb.PerEuroAsync(currency, cancellationToken) };
        IReadOnlyList<SeriesPoint> points;
        using (var performance = await LoadAsync("performance", cancellationToken)) points = PointsOf(performance.RootElement);
        try
        {
            using var holdings = await LoadAsync("holdings", cancellationToken);
            Report = ReportOf(id, holdings.RootElement);
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            // Der Verlauf hängt nicht an der Zusammensetzung.
        }

        var from = lastKnown?.AddDays(-7) ?? DateOnly.MinValue;
        return new Dictionary<string, IReadOnlyList<SeriesPoint>> { [MarketIds.Index(id)] = [.. ToDollar(points, own, usd).Where(p => p.Day >= from)] };
    }

    private async Task<JsonDocument> LoadAsync(string component, CancellationToken cancellationToken)
    {
        await using var stream = await http.GetStreamAsync("/varnish-api/blk-one01-product-data/product-data/api/v2/get-product-data?appType=PRODUCT_PAGE&appSubType=ISHARES&targetSite=de-ishares-v2&locale=de_DE&userType=individual"
            + $"&portfolioId={portfolio}&component={component}", cancellationToken);
        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
    }

    private static JsonElement Data(JsonElement root, string component, string container) =>
        root.GetProperty("componentsByNameMap").GetProperty(component).GetProperty("containersByNameMap").GetProperty(container).GetProperty("dataPointsByNameMap");

    /// <summary>Wert je Tag in der Währung des Fonds, Ausschüttungen wieder angelegt; der erste Tag ist 10.000.</summary>
    public static IReadOnlyList<SeriesPoint> PointsOf(JsonElement root)
    {
        var data = Data(root, "performance", "chart").GetProperty("performanceData");
        var (days, values) = (data.GetProperty("asOfDate"), data.GetProperty("value"));
        if (days.GetArrayLength() != values.GetArrayLength()) throw new FormatException("Tage und Werte passen in der iShares-Datei nicht zusammen.");
        return [.. days.EnumerateArray().Zip(values.EnumerateArray(), (d, v) => (Day: Day(d), Value: Number(v))).Where(p => p.Value is > 0).Select(p => new SeriesPoint(p.Day, p.Value!.Value)).OrderBy(p => p.Day)];
    }

    /// <summary>
    /// Rechnet mit dem letzten Kurs bis zum jeweiligen Tag um, genau wie <see cref="Euro"/> zurück. Tage nach dem letzten Kurs der EZB warten auf ihn; sonst stünde eine Kursbewegung der Währung einen Tag lang als Gewinn da.
    /// </summary>
    public static IReadOnlyList<SeriesPoint> ToDollar(IReadOnlyList<SeriesPoint> points, IReadOnlyList<SeriesPoint> perEuro, IReadOnlyList<SeriesPoint> usdPerEuro)
    {
        if (perEuro.Count == 0 || usdPerEuro.Count == 0) return [];
        var (last, next) = (usdPerEuro[^1].Day, 0);
        var dollars = Euro.From([.. points.Where(p => p.Day <= last)], perEuro);
        var result = new List<SeriesPoint>(dollars.Count);
        foreach (var p in dollars)
        {
            while (next < usdPerEuro.Count && usdPerEuro[next].Day <= p.Day) next++;
            if (next > 0) result.Add(p with { Value = Math.Round(p.Value * usdPerEuro[next - 1].Value, 6) });
        }

        return result;
    }

    /// <summary>Aktien des Fonds. Kurse stehen dort in verschiedenen Währungen und bleiben deshalb weg.</summary>
    public static FundReport? ReportOf(string id, JsonElement root)
    {
        var data = Data(root, "holdings", "all");
        JsonElement[] Column(string name) => [.. data.GetProperty(name).GetProperty("value").EnumerateArray()];
        var (kinds, tickers, names, sectors, countries, weights) = (Column("assetClass"), Column("ticker"), Column("issueName"), Column("sectorName"), Column("countryOfRisk"), Column("holdingPercent"));
        if (new[] { tickers, names, sectors, countries, weights }.Any(c => c.Length != kinds.Length)) return null;
        var holdings = Enumerable.Range(0, kinds.Length).Where(i => Text(kinds[i]) == "Aktien" && Number(weights[i]) is > 0)
            .Select(i => new FundHolding(Text(tickers[i]), NameOf(Text(names[i])), Sectors.GetValueOrDefault(Text(sectors[i]), Text(sectors[i])), Locations.GetValueOrDefault(Text(countries[i]), Text(countries[i])), Number(weights[i])!.Value, null))
            .OrderByDescending(h => h.Weight).ToArray();
        return holdings.Length == 0 ? null : new(id, Day(data.GetProperty("asOfDate").GetProperty("value")), holdings);
    }

    /// <summary>Airbus heißt nur hier anders als in den übrigen Dateien und stünde sonst zweimal da.</summary>
    private static string NameOf(string name) => name == "AIRBUS" ? "AIRBUS GROUP" : name;

    private static string Text(JsonElement e) => e.ValueKind == JsonValueKind.String ? e.GetString()!.Replace('\u00A0', ' ').Trim() : "";
    private static decimal? Number(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.Number => e.GetDecimal(),
        JsonValueKind.String when decimal.TryParse(e.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) => v,
        _ => null,
    };
    private static DateOnly Day(JsonElement e) => DateOnly.ParseExact(e.ToString(), "yyyyMMdd", CultureInfo.InvariantCulture);
}
