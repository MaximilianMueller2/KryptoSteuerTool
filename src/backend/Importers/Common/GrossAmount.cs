namespace KryptoSteuer.Importers.Common;

/// <summary>
/// Findet heraus, ob ein Betrag Gebühr oder Steuer schon enthält: Maßgeblich ist, welche Lesart zu Menge mal Kurs passt.
/// Passt keine, muss die Buchung geprüft werden, statt still einen falschen Betrag zu übernehmen.
/// </summary>
internal static class GrossAmount
{
    /// <summary>Kurse sind in Exporten gerundet; so viel darf der Betrag von Menge mal Kurs abweichen.</summary>
    private const decimal RelativeTolerance = 0.005m;
    private const decimal AbsoluteTolerance = 0.02m;

    /// <param name="expected">Menge mal Kurs; <c>null</c> ohne Kurs.</param>
    /// <param name="candidates">Mögliche Bruttobeträge; der erste gilt, wenn nichts anderes besser passt.</param>
    public static (decimal Gross, bool Plausible) Choose(decimal? expected, params decimal[] candidates)
    {
        var distinct = candidates.Where(c => c > 0).Distinct().ToList();
        if (distinct.Count == 0) throw new Application.Imports.ImportRowException("Der Betrag muss größer als 0 sein.");
        if (expected is not > 0) return (distinct[0], distinct.Count == 1);
        var best = distinct.MinBy(c => Math.Abs(c - expected.Value));
        return (best, Math.Abs(best - expected.Value) <= Math.Max(AbsoluteTolerance, RelativeTolerance * expected.Value));
    }
}
