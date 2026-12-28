using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.Json;
using KryptoSteuer.Api.Bitcoin;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;
using KryptoSteuer.Application.Risk;

namespace KryptoSteuer.Api.Market;

/// <summary>Wie viel Zeitungen seit 1900 über drohende Kriege schreiben: „Geopolitical Risk Index“ von Caldara und Iacoviello, frei nach CC BY mit Nennung der Autoren.</summary>
public sealed class GeopoliticalRisk(HttpClient http) : IMarketSource
{
    public string Id => "geopolitical-risk";
    public string Provider => "Geopolitical Risk Index, Caldara und Iacoviello (2022)";
    public string Website => "https://www.matteoiacoviello.com/gpr.htm";
    public IReadOnlyList<string> Series => [RiskIds.Threats];
    // Neue Werte gibt es einmal im Monat.
    public TimeSpan MaxAge => TimeSpan.FromDays(2);

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken) =>
        new Dictionary<string, IReadOnlyList<SeriesPoint>> { [RiskIds.Threats] = StataFile.Monthly(await http.GetByteArrayAsync("/gpr_files/data_gpr_export.dta", cancellationToken), "month", "GPRHT") };
}

/// <summary>„Excess Bond Premium“ der Federal Reserve: Aufschlag auf Unternehmensanleihen über das hinaus, was das Ausfallrisiko erklärt, monatlich seit 1973.</summary>
public sealed class ExcessBondPremium(HttpClient http) : IMarketSource
{
    public string Id => "excess-bond-premium";
    public string Provider => "Board of Governors of the Federal Reserve System";
    public string Website => "https://www.federalreserve.gov/econres/notes/feds-notes/updating-the-recession-risk-and-the-excess-bond-premium-20161006.html";
    public IReadOnlyList<string> Series => [RiskIds.BondPremium];
    public TimeSpan MaxAge => TimeSpan.FromDays(2);

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken) =>
        new Dictionary<string, IReadOnlyList<SeriesPoint>> { [RiskIds.BondPremium] = Parse(await http.GetStringAsync("/econres/notes/feds-notes/ebp_csv.csv", cancellationToken)) };

    public static IReadOnlyList<SeriesPoint> Parse(string csv)
    {
        var rows = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(l => l.Split(',')).ToArray();
        var column = rows.Length == 0 ? -1 : Array.IndexOf(rows[0], "ebp");
        if (column < 0) throw new FormatException("Die Datei der Notenbank hat keine Spalte „ebp“.");
        var points = new List<SeriesPoint>();
        foreach (var row in rows[1..])
            if (row.Length > column && DateOnly.TryParseExact(row[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) && double.TryParse(row[column], CultureInfo.InvariantCulture, out var value))
                points.Add(new(day, (decimal)Math.Round(value, 4)));
        return points;
    }
}

/// <summary>
/// „Composite Indicator of Systemic Stress“ (CISS) der Europäischen Zentralbank, täglich: für die USA der ganze Index seit 1980, für den Euroraum der Beitrag der Banken und Versicherer seit 1999. Einen eigenen Teil für Banken gibt es für die USA nicht.
/// </summary>
public sealed class EcbStress(HttpClient http) : IMarketSource
{
    private static readonly (string Key, string Series)[] Keys = [("CISS.D.US.Z0Z.4F.EC.SS_CIN.IDX", RiskIds.Stress), ("CISS.D.U2.Z0Z.4F.EC.SS_FIN.CON", RiskIds.EuroBanks)];

    public string Id => "ecb-stress";
    public string Provider => "Europäische Zentralbank";
    public string Website => "https://data.ecb.europa.eu/data/datasets/CISS";
    public IReadOnlyList<string> Series => [.. Keys.Select(k => k.Series)];
    public TimeSpan MaxAge => TimeSpan.FromHours(24);

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken)
    {
        var since = lastKnown is { } day ? $"&startPeriod={BitcoinJson.Day(day.AddDays(-30))}" : "";
        // Nacheinander: Der Dienst ist langsam und soll nicht zweimal zugleich gefragt werden.
        var result = new Dictionary<string, IReadOnlyList<SeriesPoint>>();
        foreach (var (key, series) in Keys)
            result[series] = Parse(await http.GetStringAsync($"/service/data/CISS/{key["CISS.".Length..]}?format=csvdata&detail=dataonly{since}", cancellationToken), key);
        return result;
    }

    public static IReadOnlyList<SeriesPoint> Parse(string csv, string key)
    {
        var rows = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(l => l.Split(',')).ToArray();
        var (id, when, what) = rows.Length == 0 ? (-1, -1, -1) : (Array.IndexOf(rows[0], "KEY"), Array.IndexOf(rows[0], "TIME_PERIOD"), Array.IndexOf(rows[0], "OBS_VALUE"));
        if (id < 0 || when < 0 || what < 0) throw new FormatException("Die Antwort der EZB hat nicht den erwarteten Aufbau.");
        var points = new List<SeriesPoint>();
        foreach (var row in rows[1..])
            if (row.Length > Math.Max(when, what) && row[id] == key && DateOnly.TryParseExact(row[when], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) && double.TryParse(row[what], CultureInfo.InvariantCulture, out var value) && double.IsFinite(value))
                points.Add(new(day, (decimal)Math.Round(value, 6)));
        return points;
    }
}

/// <summary>Nachfrage bei Auktionen zehnjähriger US-Staatsanleihen samt Aufstockungen, ohne inflationsgeschützte: Gebote geteilt durch die angebotene Menge, vom US-Finanzministerium (gemeinfrei).</summary>
public sealed class TreasuryAuctions(HttpClient http) : IMarketSource
{
    public string Id => "treasury-auctions";
    public string Provider => "U.S. Department of the Treasury, Fiscal Data";
    public string Website => "https://fiscaldata.treasury.gov/datasets/treasury-securities-auctions-data/";
    public IReadOnlyList<string> Series => [RiskIds.Auctions];
    public TimeSpan MaxAge => TimeSpan.FromHours(24);

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken) => new Dictionary<string, IReadOnlyList<SeriesPoint>>
    {
        // Alle Auktionen passen auf eine Seite.
        [RiskIds.Auctions] = Parse(await http.GetStringAsync(
            "/services/api/fiscal_service/v1/accounting/od/auctions_query?fields=auction_date,bid_to_cover_ratio&filter=security_type:eq:Note,original_security_term:eq:10-Year,inflation_index_security:eq:No&sort=auction_date&page%5Bsize%5D=10000", cancellationToken)),
    };

    public static IReadOnlyList<SeriesPoint> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("data", out var rows)) throw new FormatException("Die Antwort des US-Finanzministeriums hat nicht den erwarteten Aufbau.");
        var points = new SortedDictionary<DateOnly, decimal>();
        // Angekündigte und sehr alte Auktionen tragen statt der Zahl den Text „null“.
        foreach (var row in rows.EnumerateArray())
            if (decimal.TryParse(row.GetProperty("bid_to_cover_ratio").GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var cover) && cover > 0)
                points[DateOnly.ParseExact(row.GetProperty("auction_date").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture)] = cover;
        return [.. points.Select(p => new SeriesPoint(p.Key, p.Value))];
    }
}

/// <summary>Liest eine Spalte mit Monatswerten aus einer Datei von Stata, Version 118 (https://www.stata.com/help.cgi?dta).</summary>
public static class StataFile
{
    private const int NameLength = 129;
    private const ushort Double = 65526, Float = 65527, Long = 65528, Int = 65529, Byte = 65530, MaxText = 2045;
    private static readonly DateOnly First = new(1960, 1, 1);

    public static IReadOnlyList<SeriesPoint> Monthly(ReadOnlySpan<byte> file, string month, string value)
    {
        var map = After(file, "<map>");
        if (file.IndexOf("<release>118</release><byteorder>LSF</byteorder>"u8) is not (> 0 and < 100) || map + 14 * 8 > file.Length) throw new FormatException("Unbekannter Aufbau der Stata-Datei.");
        int Offset(ReadOnlySpan<byte> all, int i) => checked((int)BinaryPrimitives.ReadInt64LittleEndian(all[(map + i * 8)..]));
        var types = Offset(file, 2) + "<variable_types>".Length;
        var names = Offset(file, 3) + "<varnames>".Length;
        var count = (Offset(file, 3) - types - "</variable_types>".Length) / 2;
        var data = file[(Offset(file, 9) + "<data>".Length)..(Offset(file, 10) - "</data>".Length)];

        var columns = new Dictionary<string, (int At, ushort Type)>();
        var width = 0;
        for (var i = 0; i < count; i++)
        {
            var type = BinaryPrimitives.ReadUInt16LittleEndian(file[(types + i * 2)..]);
            var name = file.Slice(names + i * NameLength, NameLength);
            columns[Encoding.UTF8.GetString(name[..name.IndexOf((byte)0)])] = (width, type);
            width += type switch { Double => 8, Float or Long => 4, Int => 2, Byte => 1, <= MaxText => type, _ => 8 };
        }

        if (!columns.TryGetValue(month, out var when) || !columns.TryGetValue(value, out var what)) throw new FormatException($"Die Stata-Datei hat keine Spalte „{value}“.");
        var points = new List<SeriesPoint>();
        for (var row = 0; row + width <= data.Length; row += width)
            if (Number(data[(row + when.At)..], when.Type) is { } m && Number(data[(row + what.At)..], what.Type) is { } v)
                points.Add(new(First.AddMonths((int)m), (decimal)Math.Round(v, 4)));
        return points;
    }

    private static int After(ReadOnlySpan<byte> file, string tag) => file.IndexOf(Encoding.ASCII.GetBytes(tag)) is var at and >= 0 ? at + tag.Length : throw new FormatException("Unbekannter Aufbau der Stata-Datei.");

    /// <summary>Fehlende Werte stehen in Stata als die größten Zahlen des jeweiligen Typs.</summary>
    private static double? Number(ReadOnlySpan<byte> at, ushort type) => type switch
    {
        Double => BinaryPrimitives.ReadDoubleLittleEndian(at) is var d && d < 8.988e307 ? d : null,
        Float => BinaryPrimitives.ReadSingleLittleEndian(at) is var f && f < 1.701e38 ? f : null,
        Long => BinaryPrimitives.ReadInt32LittleEndian(at) is var l && l <= 2147483620 ? l : null,
        Int => BinaryPrimitives.ReadInt16LittleEndian(at) is var s && s <= 32740 ? s : null,
        Byte => (sbyte)at[0] is var b && b <= 100 ? b : null,
        _ => null,
    };
}
