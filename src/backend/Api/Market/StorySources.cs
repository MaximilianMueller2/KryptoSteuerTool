using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Api.Market;

/// <summary>Konjunktur, Inflation und Zinsen von 18 Ländern aus der offenen Schnittstelle der OECD (CC BY 4.0, höchstens 60 Abrufe je Stunde; die App braucht zwei am Tag).</summary>
public sealed class OecdCountries(HttpClient http) : IMarketSource
{
    private const string Indicators = "OECD.SDD.STES,DSD_KEI@DF_KEI,", Inflation = "OECD.SDD.TPS,DSD_PRICES_COICOP2018@DF_PRICES_C2018_ALL,";
    private static readonly string[] Wanted = [.. StoryIds.Measures.Select(m => m.ToUpperInvariant())];

    /// <summary>In der neueren Preisreihe heißt der Euroraum anders.</summary>
    private const string EuroArea = "EA20", EuroAreaPrices = "EA";

    /// <summary>Für diese Länder führt die OECD einen Frühindikator.</summary>
    public static readonly IReadOnlyList<string> WithLeading = ["USA", "CAN", "DEU", "FRA", "GBR", "ITA", "ESP", "JPN", "CHN", "IND", "KOR", "AUS", "BRA", "MEX", "ZAF"];

    public string Id => "oecd";
    public string Provider => "OECD";
    public string Website => "https://data-explorer.oecd.org/";

    /// <summary>Nur die Frühindikatoren stehen hier, denn sie gibt es überall und bis heute. Die übrigen Reihen kommen im selben Abruf; manche enden früher, und daran soll sich der Abruf nicht richten.</summary>
    public IReadOnlyList<string> Series => [.. WithLeading.Select(c => StoryIds.Oecd(StoryIds.Leading, c))];
    public TimeSpan MaxAge => TimeSpan.FromHours(12);

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken)
    {
        // Frühindikatoren werden jeden Monat für viele Jahre neu berechnet.
        var from = (lastKnown?.AddYears(-3) ?? new DateOnly(1990, 1, 1)).ToString("yyyy-MM", CultureInfo.InvariantCulture);
        var result = new Dictionary<string, SortedDictionary<DateOnly, decimal>>();
        Read(await GetAsync($"{Indicators}/{string.Join('+', Countries.Codes)}.M.{string.Join('+', Wanted)}....", from, cancellationToken), result, row => row("MEASURE") == "CP" && row("TRANSFORMATION") != "GY" ? null : row("MEASURE"));
        // Für viele Länder endet die Inflation dort Ende 2025; die neuere Reihe führt sie fort. „N“ ist die nationale Berechnung, für den Euroraum gibt es nur die gemeinsame.
        var codes = string.Join('+', Countries.Codes.Select(c => c == EuroArea ? EuroAreaPrices : c));
        Read(await GetAsync($"{Inflation}/{codes}.M..CPI.PA._T.N.GY", from, cancellationToken), result, row => row("METHODOLOGY") == "N" || row("REF_AREA") == EuroAreaPrices ? "CP" : null);
        return result.ToDictionary(r => r.Key, r => (IReadOnlyList<SeriesPoint>)[.. r.Value.Select(p => new SeriesPoint(p.Key, p.Value))]);
    }

    private Task<string> GetAsync(string query, string from, CancellationToken cancellationToken) =>
        http.GetStringAsync($"/public/rest/data/{query}?startPeriod={from}&dimensionAtObservation=AllDimensions&format=csvfile", cancellationToken);

    private static void Read(string csv, Dictionary<string, SortedDictionary<DateOnly, decimal>> result, Func<Func<string, string>, string?> measure)
    {
        var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var header = lines[0].TrimStart('\uFEFF').Split(',');
        int Column(string name) => Array.IndexOf(header, name) is >= 0 and var i ? i : throw new FormatException($"Spalte „{name}“ fehlt in der Antwort der OECD.");
        int area = Column("REF_AREA"), period = Column("TIME_PERIOD"), value = Column("OBS_VALUE");
        foreach (var line in lines.Skip(1))
        {
            var cells = line.Split(',');
            if (cells.Length < header.Length || measure(name => cells[Column(name)]) is not { } id) continue;
            if (!DateOnly.TryParseExact(cells[period] + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                || !double.TryParse(cells[value], NumberStyles.Float, CultureInfo.InvariantCulture, out var number) || !double.IsFinite(number)) continue;
            var key = StoryIds.Oecd(id.ToLowerInvariant(), cells[area] == EuroAreaPrices ? EuroArea : cells[area]);
            if (!result.TryGetValue(key, out var points)) result[key] = points = [];
            points[day] = (decimal)Math.Round(number, 4);
        }
    }
}

/// <summary>Lager an Rohöl, Diesel, Benzin und Erdgas in den USA, je Woche; frei verwendbare Daten der US-Energiebehörde (EIA).</summary>
public sealed partial class EnergyStocks(HttpClient http) : IMarketSource
{
    private static readonly (string Path, string Series)[] Pages =
    [
        ("/dnav/pet/hist/LeafHandler.ashx?n=PET&s=WCESTUS1&f=W", StoryIds.OilStocks), ("/dnav/ng/hist/nw2_epg0_swo_r48_bcfw.htm", StoryIds.GasStocks),
        ("/dnav/pet/hist/LeafHandler.ashx?n=PET&s=WDISTUS1&f=W", StoryIds.DieselStocks), ("/dnav/pet/hist/LeafHandler.ashx?n=PET&s=WGTSTUS1&f=W", StoryIds.PetrolStocks),
    ];

    [GeneratedRegex(@"<td class='B6'>(?:&nbsp;|\s)*(\d{4})-[A-Z][a-z]{2}</td>(.*?)</tr>", RegexOptions.Singleline)]
    private static partial Regex Month();

    [GeneratedRegex(@"<td class='B5'>(\d\d)/(\d\d)(?:&nbsp;)*</td>\s*<td class='B3'>([\d,.]+)")]
    private static partial Regex Week();

    public string Id => "eia-stocks";
    public string Provider => "U.S. Energy Information Administration";
    public string Website => "https://www.eia.gov/petroleum/supply/weekly/";
    public IReadOnlyList<string> Series => [.. Pages.Select(p => p.Series)];
    public TimeSpan MaxAge => TimeSpan.FromHours(12);

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken)
    {
        var from = lastKnown?.AddDays(-60) ?? DateOnly.MinValue;
        var result = new Dictionary<string, IReadOnlyList<SeriesPoint>>();
        foreach (var (path, series) in Pages) result[series] = [.. Parse(await http.GetStringAsync(path, cancellationToken)).Where(p => p.Day >= from)];
        return result;
    }

    /// <summary>Eine Zeile je Monat mit bis zu fünf Wochen.</summary>
    public static IReadOnlyList<SeriesPoint> Parse(string html)
    {
        var points = Month().Matches(html).SelectMany(m => Week().Matches(m.Groups[2].Value).Select(w => new SeriesPoint(
            new(Number(m.Groups[1]), Number(w.Groups[1]), Number(w.Groups[2])), decimal.Parse(w.Groups[3].Value, NumberStyles.Number, CultureInfo.InvariantCulture)))).OrderBy(p => p.Day).ToArray();
        return points.Length > 0 ? points : throw new FormatException("Die Seite der US-Energiebehörde enthält keine Wochenwerte.");
    }

    private static int Number(Group group) => int.Parse(group.Value, CultureInfo.InvariantCulture);
}

/// <summary>Erdgas unter der Erde in den USA, je Monat seit 1973, für die Rückrechnung der Kursprognose; frei verwendbare Daten der US-Energiebehörde (EIA).</summary>
public sealed partial class GasStorage(HttpClient http) : IMarketSource
{
    [GeneratedRegex(@"<td class='B4'>(?:&nbsp;|\s)*(\d{4})</td>(.*?)</tr>", RegexOptions.Singleline)]
    private static partial Regex Year();

    [GeneratedRegex(@"<td class='B3'>([^<]*)</td>")]
    private static partial Regex Cell();

    public string Id => "eia-storage";
    public string Provider => "U.S. Energy Information Administration";
    public string Website => "https://www.eia.gov/naturalgas/storage/";
    public IReadOnlyList<string> Series => [StoryIds.GasStorage];
    public TimeSpan MaxAge => TimeSpan.FromDays(3);

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken)
    {
        // Die Behörde berichtigt Monatswerte noch lange danach.
        var from = lastKnown?.AddYears(-2) ?? DateOnly.MinValue;
        return new Dictionary<string, IReadOnlyList<SeriesPoint>> { [StoryIds.GasStorage] = [.. Parse(await http.GetStringAsync("/dnav/ng/hist/n5020us2m.htm", cancellationToken)).Where(p => p.Day >= from)] };
    }

    /// <summary>Eine Zeile je Jahr mit zwölf Monaten; fehlende sind leer.</summary>
    public static IReadOnlyList<SeriesPoint> Parse(string html)
    {
        var points = Year().Matches(html).SelectMany(y => Cell().Matches(y.Groups[2].Value).Take(12)
            .Select((c, i) => (Month: i + 1, Known: decimal.TryParse(c.Groups[1].Value.Replace("&nbsp;", "", StringComparison.Ordinal), NumberStyles.Number, CultureInfo.InvariantCulture, out var v), Value: v))
            .Where(c => c.Known).Select(c => new SeriesPoint(new(int.Parse(y.Groups[1].Value, CultureInfo.InvariantCulture), c.Month, 1), c.Value))).ToArray();
        return points.Length > 0 ? points : throw new FormatException("Die Seite der US-Energiebehörde enthält keine Monatswerte.");
    }
}

/// <summary>Weltweite Vorräte an Weizen, Mais, Sojabohnen, Kaffee und Zucker im Verhältnis zum Verbrauch, aus der freien Datenbank des US-Landwirtschaftsministeriums (USDA, PSD). Neue Schätzungen gibt es einmal im Monat.</summary>
public sealed class CropReserves(HttpClient http) : IMarketSource
{
    private static readonly (string File, string Name, string Asset, string Use)[] Files =
    [
        ("grains_pulses", "Wheat", "wheat", "Domestic Consumption"), ("grains_pulses", "Corn", "corn", "Domestic Consumption"), ("oilseeds", "Oilseed, Soybean", "soy", "Domestic Consumption"),
        ("coffee", "Coffee, Green", "coffee", "Domestic Consumption"), ("sugar", "Sugar, Centrifugal", "sugar", "Human Dom. Consumption"),
    ];

    public string Id => "usda-reserves";
    public string Provider => "U.S. Department of Agriculture, Foreign Agricultural Service";
    public string Website => "https://apps.fas.usda.gov/psdonline/";
    public IReadOnlyList<string> Series => [.. Files.Select(f => StoryIds.Reserves(f.Asset))];
    public TimeSpan MaxAge => TimeSpan.FromDays(2);

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken)
    {
        var result = new Dictionary<string, IReadOnlyList<SeriesPoint>>();
        foreach (var file in Files.GroupBy(f => f.File))
        {
            await using var stream = new MemoryStream(await http.GetByteArrayAsync($"/psdonline/downloads/psd_{file.Key}_csv.zip", cancellationToken));
            using var zip = new ZipArchive(stream);
            using var reader = new StreamReader((zip.Entries.FirstOrDefault(e => e.Name.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) ?? throw new FormatException("Die Datei des Landwirtschaftsministeriums enthält keine Tabelle.")).Open());
            foreach (var (asset, points) in Parse(reader, [.. file.Select(f => (f.Name, f.Asset, f.Use))])) result[StoryIds.Reserves(asset)] = points;
        }

        return result;
    }

    /// <summary>Eine Zeile je Land, Erntejahr und Angabe; die Welt ist die Summe.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> Parse(TextReader reader, IReadOnlyList<(string Name, string Asset, string Use)> wanted)
    {
        var header = Cells(reader.ReadLine() ?? "");
        int Column(string name) => header.IndexOf(name) is >= 0 and var i ? i : throw new FormatException($"Spalte „{name}“ fehlt in der Datei des Landwirtschaftsministeriums.");
        int crop = Column("Commodity_Description"), year = Column("Market_Year"), kind = Column("Attribute_Description"), value = Column("Value");
        var sums = wanted.ToDictionary(w => w.Name, _ => new SortedDictionary<int, (decimal Left, decimal Used)>());
        while (reader.ReadLine() is { } line)
        {
            var cells = Cells(line);
            if (cells.Count <= value || !sums.TryGetValue(cells[crop], out var years) || !decimal.TryParse(cells[value], NumberStyles.Number, CultureInfo.InvariantCulture, out var amount)) continue;
            var (left, used) = (cells[kind] == "Ending Stocks", cells[kind] == wanted.First(w => w.Name == cells[crop]).Use);
            if (!left && !used) continue;
            var y = int.Parse(cells[year], CultureInfo.InvariantCulture);
            var sum = years.GetValueOrDefault(y);
            years[y] = left ? sum with { Left = sum.Left + amount } : sum with { Used = sum.Used + amount };
        }

        return wanted.ToDictionary(w => w.Asset, w => (IReadOnlyList<SeriesPoint>)[.. sums[w.Name].Where(y => y.Value is { Left: > 0, Used: > 0 }).Select(y => new SeriesPoint(new(y.Key, 1, 1), Math.Round(y.Value.Left / y.Value.Used * 100, 3)))]);
    }

    /// <summary>Texte mit Komma stehen in Anführungszeichen.</summary>
    private static List<string> Cells(string line)
    {
        var cells = new List<string>();
        var (start, quoted) = (0, false);
        for (var i = 0; i <= line.Length; i++)
        {
            if (i < line.Length && line[i] == '"') quoted = !quoted;
            if (i < line.Length && (line[i] != ',' || quoted)) continue;
            cells.Add(line[start..i].Trim().Trim('"'));
            start = i + 1;
        }

        return cells;
    }
}
