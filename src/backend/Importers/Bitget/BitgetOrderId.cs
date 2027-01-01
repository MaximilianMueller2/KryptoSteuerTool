using System.Globalization;

namespace KryptoSteuer.Importers.Bitget;

/// <summary>
/// Bitget-Buchungsnummern enthalten ihren Zeitpunkt: die oberen Bits (Nummer &gt;&gt; 22) sind Millisekunden seit <see cref="Epoch"/>.
/// An einem echten Export nachgewiesen (5.353 Zeilen aus Futures und Spot, Abweichung zur Spalte Date höchstens 5 Sekunden; die absolute
/// Lage folgt aus den Funding-Zeitpunkten). Damit lässt sich die Zeitzone einer Datei ohne Funding-Zeilen bestimmen.
/// </summary>
public static class BitgetOrderId
{
    public static readonly DateTimeOffset Epoch = new(2015, 7, 1, 4, 45, 19, 678, TimeSpan.Zero);

    private static readonly TimeSpan Step = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan Tolerance = TimeSpan.FromMinutes(1);

    public static DateTimeOffset? TimeOf(string id) =>
        long.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number >> 22 > 0
            ? Epoch.AddMilliseconds(number >> 22)
            : null;

    /// <summary>Kleinste Nummer zu einem Zeitpunkt, um Buchungen ohne eigene Nummer einzuordnen.</summary>
    public static string At(DateTimeOffset time) => ((long)(time - Epoch).TotalMilliseconds << 22).ToString(CultureInfo.InvariantCulture);

    /// <summary>Verschiebung zu UTC, wenn mindestens 90 % der Zeilen dieselbe ergeben; sonst <c>null</c> (z. B. andere Nummernart).</summary>
    public static TimeSpan? DetectOffset(IReadOnlyCollection<(string Id, DateTime Local)> rows)
    {
        if (rows.Count == 0) return null;

        var best = rows.Select(r => OffsetOf(r.Id, r.Local)).OfType<TimeSpan>().GroupBy(o => o).MaxBy(g => g.Count());
        return best is not null && best.Count() >= rows.Count * 0.9 ? best.Key : null;
    }

    private static TimeSpan? OffsetOf(string id, DateTime local)
    {
        if (TimeOf(id) is not { } utc) return null;
        var difference = local - utc.UtcDateTime;
        var rounded = Step * Math.Round(difference / Step);
        return rounded.Duration() <= TimeSpan.FromHours(14) && (difference - rounded).Duration() <= Tolerance ? rounded : null;
    }
}
