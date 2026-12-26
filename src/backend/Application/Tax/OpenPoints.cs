using KryptoSteuer.TaxEngine.Model;

namespace KryptoSteuer.Application.Tax;

/// <summary>
/// Zählt offene Punkte so, wie der Nutzer sie klären kann: „Berechnung angehalten“ ist nur die Folge eines anderen Punkts und zählt nicht mit.
/// Gibt es ausschließlich Folgepunkte, zählen sie, damit ein Entwurf nie „0 offen“ meldet.
/// </summary>
public static class OpenPoints
{
    public static int Count(IEnumerable<ReviewFinding> findings) => Count(findings.Select(f => f.Kind.ToString()));

    public static int Count(IEnumerable<string?> kinds)
    {
        var all = kinds.ToList();
        var own = all.Count(k => k != nameof(FindingKind.AssetBlocked));
        return own > 0 ? own : all.Count;
    }
}
