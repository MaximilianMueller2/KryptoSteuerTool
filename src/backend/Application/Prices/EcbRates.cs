using System.Globalization;

namespace KryptoSteuer.Application.Prices;

/// <summary>
/// Parser für die EZB-Referenzkurse (Datei <c>eurofxref-hist.csv</c>): erste Zeile mit Spaltennamen (<c>Date,USD,JPY,...</c>),
/// danach je Tag eine Zeile, neueste zuerst; nicht veröffentlichte Werte stehen als <c>N/A</c>.
/// </summary>
public static class EcbRates
{
    public sealed record Rate(DateOnly Date, decimal UsdPerEur);

    public static IReadOnlyList<Rate> ParseUsd(string csv) => [.. Parse(csv, "USD").Select(r => new Rate(r.Date, r.PerEur))];

    /// <summary>Ob die Datei diese Währung führt; die EZB nennt nicht alle.</summary>
    public static bool Has(string csv, string currency)
    {
        var end = csv.IndexOfAny(['\r', '\n']);
        return (end < 0 ? csv : csv[..end]).Split(',').Any(h => h.Trim().Equals(currency, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Einheiten einer Währung je Euro, ältester Tag zuerst.</summary>
    /// <exception cref="FormatException">Die Datei hat keine Spalte für die Währung.</exception>
    public static IReadOnlyList<(DateOnly Date, decimal PerEur)> Parse(string csv, string currency)
    {
        var lines = csv.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0) return [];

        var header = lines[0].Split(',').Select(h => h.Trim()).ToList();
        var dateIndex = header.FindIndex(h => h.Equals("Date", StringComparison.OrdinalIgnoreCase));
        var index = header.FindIndex(h => h.Equals(currency, StringComparison.OrdinalIgnoreCase));
        if (dateIndex < 0 || index < 0)
            throw new FormatException($"Die Datei enthält keine Spalten 'Date' und '{currency}' (erwartet: EZB eurofxref-hist.csv).");

        var rates = new List<(DateOnly Date, decimal PerEur)>();
        foreach (var line in lines.Skip(1))
        {
            var cells = line.Split(',');
            if (cells.Length <= Math.Max(dateIndex, index)) continue;
            if (!DateOnly.TryParseExact(cells[dateIndex].Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) continue;
            if (!decimal.TryParse(cells[index].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var rate) || rate <= 0) continue;
            rates.Add((date, rate));
        }

        return [.. rates.OrderBy(r => r.Date)];
    }
}
