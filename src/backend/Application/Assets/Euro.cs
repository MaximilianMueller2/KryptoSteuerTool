using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Application.Assets;

/// <summary>Rechnet Reihen in US-Dollar mit den Referenzkursen der EZB in Euro um. Nur für die Anzeige im Bereich „Markt“.</summary>
public static class Euro
{
    /// <param name="usdPerEur">US-Dollar je Euro, nach Tag sortiert. An Tagen ohne Kurs gilt der letzte davor; Werte vor dem ersten Kurs entfallen.</param>
    /// <param name="monthly">Monatsdurchschnitte, geführt unter dem Monatsersten: Es zählt der Kurs in der Monatsmitte.</param>
    public static IReadOnlyList<SeriesPoint> From(IReadOnlyList<SeriesPoint> usd, IReadOnlyList<SeriesPoint> usdPerEur, bool monthly = false)
    {
        var result = new List<SeriesPoint>(usd.Count);
        var next = 0;
        foreach (var p in usd)
        {
            for (var day = monthly ? p.Day.AddDays(14) : p.Day; next < usdPerEur.Count && usdPerEur[next].Day <= day; next++) { }
            if (next > 0) result.Add(p with { Value = p.Value / usdPerEur[next - 1].Value });
        }

        return result;
    }
}
