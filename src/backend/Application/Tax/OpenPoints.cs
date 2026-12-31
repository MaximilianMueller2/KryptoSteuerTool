using KryptoSteuer.TaxEngine.Model;

namespace KryptoSteuer.Application.Tax;

/// <summary>
/// Zählt offene Punkte so, wie der Nutzer sie klären kann: „Berechnung angehalten“ ist nur die Folge eines anderen Punkts und zählt nicht mit.
/// Gibt es ausschließlich Folgepunkte, zählen sie, damit ein Entwurf nie „0 offen“ meldet.
/// Hinweise halten nichts an und zählen nie: Der Nutzer soll sie sehen, muss aber nichts tun.
/// </summary>
public static class OpenPoints
{
    public static int Count(IEnumerable<ReviewFinding> findings) => Count(findings.Select(f => f.Kind.ToString()));

    public static bool IsHint(FindingKind kind) => kind is FindingKind.FuturesUncovered or FindingKind.MissingFutures;

    private static bool IsHint(string? kind) => kind is nameof(FindingKind.FuturesUncovered) or nameof(FindingKind.MissingFutures);

    public static int Count(IEnumerable<string?> kinds)
    {
        var all = kinds.Where(k => !IsHint(k)).ToList();
        var own = all.Count(k => k != nameof(FindingKind.AssetBlocked));
        return own > 0 ? own : all.Count;
    }
}
