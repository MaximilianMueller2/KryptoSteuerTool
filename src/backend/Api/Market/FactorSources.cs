using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using KryptoSteuer.Api.Bitcoin;
using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Api.Market;

/// <summary>
/// Monatspreise von Rohstoffen seit 1960 aus dem „Pink Sheet“ der Weltbank (CC BY 4.0). Die Adresse der Datei ändert sich jedes Jahr; die feste Seite „Commodity Markets“ verweist auf die aktuelle.
/// </summary>
/// <param name="file">Feste Adresse der Datei, falls der Verweis einmal nicht zu finden ist.</param>
public sealed partial class WorldBankPrices(HttpClient http, string? file = null) : IMarketSource
{
    private const string Page = "/en/research/commodity-markets", Sheet = "Monthly Prices";

    /// <summary>Spalten der Datei. Weizen ist US-Winterweizen (HRW), Kaffee die Sorte Arabica, Zucker der Weltmarktpreis.</summary>
    private static readonly (string Column, string Asset)[] Columns =
    [
        ("Gold", "gold"), ("Silver", "silver"), ("Platinum", "platinum"), ("Crude oil, Brent", "oil"), ("Natural gas, US", "gas"), ("Copper", "copper"), ("Aluminum", "aluminium"), ("Wheat, US HRW", "wheat"),
        ("Maize", "corn"), ("Soybeans", "soy"), ("Coffee, Arabica", "coffee"), ("Cocoa", "cocoa"), ("Sugar, world", "sugar"),
    ];

    [GeneratedRegex("""https://thedocs\.worldbank\.org/[^"'<>\s]+/CMO-Historical-Data-Monthly\.xlsx""")]
    private static partial Regex Link { get; }

    [GeneratedRegex(@"^(\d{4})M(\d{2})$")]
    private static partial Regex Period { get; }

    public string Id => "worldbank";
    public string Provider => "The World Bank: Commodity Price Data (The Pink Sheet), CC BY 4.0";
    public string Website => "https://www.worldbank.org/en/research/commodity-markets";
    public IReadOnlyList<string> Series => [.. Columns.Select(c => FactorIds.WorldBank(c.Asset))];
    // Die Datei erscheint einmal im Monat.
    public TimeSpan MaxAge => TimeSpan.FromHours(24);

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken)
    {
        var address = string.IsNullOrWhiteSpace(file) ? Link.Match(await http.GetStringAsync(Page, cancellationToken)).Value : file;
        if (address.Length == 0) throw new FormatException("Die Seite der Weltbank verweist nicht mehr auf die Datei mit den Monatspreisen.");
        return Parse(await http.GetByteArrayAsync(address, cancellationToken));
    }

    // Frühere Monate werden gelegentlich berichtigt, deshalb immer alles.
    public static IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> Parse(byte[] workbook)
    {
        var rows = Workbook.Read(workbook, Sheet);
        var header = rows.FirstOrDefault(r => r.Values.Any(v => v.Trim() == "Gold")) ?? throw new FormatException("In der Datei der Weltbank fehlt die Kopfzeile.");
        var result = Columns.ToDictionary(c => FactorIds.WorldBank(c.Asset), c => new List<SeriesPoint>());
        // Hinter manchen Namen stehen Sterne für Fußnoten.
        var columns = Columns.Select(c => (Key: header.FirstOrDefault(h => h.Value.TrimEnd(' ', '*').Trim() == c.Column).Key ?? throw new FormatException($"Spalte „{c.Column}“ fehlt in der Datei der Weltbank."), c.Asset)).ToArray();
        foreach (var row in rows)
        {
            if (!row.TryGetValue("A", out var label) || Period.Match(label.Trim()) is not { Success: true } period) continue;
            var day = new DateOnly(int.Parse(period.Groups[1].Value, CultureInfo.InvariantCulture), int.Parse(period.Groups[2].Value, CultureInfo.InvariantCulture), 1);
            foreach (var (key, asset) in columns)
                // Fehlende Preise stehen als „…“ da.
                if (row.TryGetValue(key, out var text) && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var price) && price > 0)
                    result[FactorIds.WorldBank(asset)].Add(new(day, Math.Round((decimal)price, 6)));
        }

        return result.ToDictionary(r => r.Key, r => (IReadOnlyList<SeriesPoint>)r.Value);
    }
}

/// <summary>Liest ein Tabellenblatt einer Excel-Datei: je Zeile Spaltenbuchstabe und Text.</summary>
internal static class Workbook
{
    /// <summary>Mehr entpackt die App nicht; die Datei der Weltbank liegt weit darunter.</summary>
    private const long Limit = 50_000_000;

    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main", Office = "http://schemas.openxmlformats.org/officeDocument/2006/relationships",
        Package = "http://schemas.openxmlformats.org/package/2006/relationships";

    public static IReadOnlyList<IReadOnlyDictionary<string, string>> Read(byte[] file, string sheet)
    {
        using var zip = new ZipArchive(new MemoryStream(file), ZipArchiveMode.Read);
        var id = Load(zip, "xl/workbook.xml").Descendants(Main + "sheet").FirstOrDefault(s => (string?)s.Attribute("name") == sheet)?.Attribute(Office + "id")?.Value ?? throw new FormatException($"Das Blatt „{sheet}“ fehlt.");
        var target = Load(zip, "xl/_rels/workbook.xml.rels").Descendants(Package + "Relationship").First(r => (string?)r.Attribute("Id") == id).Attribute("Target")!.Value;
        string[] texts = [.. Load(zip, "xl/sharedStrings.xml").Descendants(Main + "si").Select(s => string.Concat(s.Descendants(Main + "t").Select(t => t.Value)))];
        return [.. Load(zip, target.StartsWith('/') ? target[1..] : "xl/" + target).Descendants(Main + "row").Select(row => row.Elements(Main + "c")
            .Select(c => (Column: ((string)c.Attribute("r")!).TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9'), Value: Text(c))).Where(c => c.Value is not null).ToDictionary(c => c.Column, c => c.Value!))];

        string? Text(XElement cell) => (string?)cell.Attribute("t") switch
        {
            "s" => cell.Element(Main + "v") is { } index ? texts[int.Parse(index.Value, CultureInfo.InvariantCulture)] : null,
            "inlineStr" => string.Concat(cell.Descendants(Main + "t").Select(t => t.Value)),
            _ => cell.Element(Main + "v")?.Value,
        };
    }

    private static XDocument Load(ZipArchive zip, string name)
    {
        var entry = zip.GetEntry(name) ?? throw new FormatException($"Die Excel-Datei ist unvollständig ({name}).");
        if (entry.Length > Limit) throw new FormatException("Die Excel-Datei ist unerwartet groß.");
        using var reader = XmlReader.Create(entry.Open(), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, CloseInput = true });
        return XDocument.Load(reader);
    }
}

/// <summary>Wer am Terminmarkt auf steigende und fallende Preise setzt: Wochenbericht „Commitments of Traders“ der US-Aufsicht CFTC (gemeinfrei, ohne Anmeldung).</summary>
public sealed class FuturesPositions(HttpClient http) : IMarketSource
{
    /// <summary>Nummern der Kontrakte bei der CFTC. Öl ist WTI, weil für Brent erst seit 2011 berichtet wird; für Aluminium gibt es keine lange Reihe. Der S&amp;P 500 (E-mini) dient nur dem Risiko-Barometer.</summary>
    private static readonly (string Code, string Asset)[] Contracts =
    [
        ("088691", "gold"), ("084691", "silver"), ("076651", "platinum"), ("075651", "palladium"), ("067651", "oil"), ("023651", "gas"), ("085692", "copper"), ("001602", "wheat"), ("002602", "corn"), ("005602", "soy"),
        ("083731", "coffee"), ("073732", "cocoa"), ("080732", "sugar"), ("13874A", "sp500"),
    ];

    private const string Code = "cftc_contract_market_code", Day = "report_date_as_yyyy_mm_dd", Open = "open_interest_all", Long = "noncomm_positions_long_all", Short = "noncomm_positions_short_all";

    public string Id => "cftc";
    public string Provider => "U.S. Commodity Futures Trading Commission";
    public string Website => "https://www.cftc.gov/MarketReports/CommitmentsofTraders/index.htm";
    public IReadOnlyList<string> Series => [.. Contracts.Select(c => FactorIds.Positions(c.Asset))];
    public TimeSpan MaxAge => TimeSpan.FromHours(12);

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken)
    {
        // Berichte werden selten berichtigt; vier Wochen Überschneidung genügen.
        var where = $"{Code} in({string.Join(',', Contracts.Select(c => $"'{c.Code}'"))}) and {Day} >= '{BitcoinJson.Day(lastKnown?.AddDays(-28) ?? new(1986, 1, 1))}'";
        var url = $"/resource/6dca-aqww.json?$select={string.Join(',', Code, Day, Open, Long, Short)}&$where={Uri.EscapeDataString(where)}&$order={Day},{Code}&$limit=50000";
        using var doc = JsonDocument.Parse(await http.GetStringAsync(url, cancellationToken));
        var result = Contracts.ToDictionary(c => c.Code, _ => new SortedDictionary<DateOnly, decimal>());
        foreach (var row in doc.RootElement.EnumerateArray())
            if (result.TryGetValue(row.GetProperty(Code).GetString()!.Trim(), out var points) && Number(row, Open) is > 0 and var open && Number(row, Long) is { } bought && Number(row, Short) is { } sold)
                points[DateOnly.ParseExact(row.GetProperty(Day).GetString()![..10], "yyyy-MM-dd", CultureInfo.InvariantCulture)] = Math.Round((bought - sold) / open * 100, 2);
        return Contracts.ToDictionary(c => FactorIds.Positions(c.Asset), c => (IReadOnlyList<SeriesPoint>)[.. result[c.Code].Select(p => new SeriesPoint(p.Key, p.Value))]);
    }

    private static decimal? Number(JsonElement row, string name) =>
        row.TryGetProperty(name, out var v) && decimal.TryParse(v.ValueKind == JsonValueKind.String ? v.GetString() : v.GetRawText(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;
}
