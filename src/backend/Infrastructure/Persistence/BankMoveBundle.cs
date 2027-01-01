namespace KryptoSteuer.Infrastructure.Persistence;

/// <summary>
/// Gegenüber und Zweck aller Bankumsätze als ein verschlüsseltes Paket im Speicher. Jede Auswertung des Finanzplans braucht sie alle; einzeln entschlüsselt kostete das gemessen ein Drittel ihrer Rechenzeit.
/// Klartext bleibt auch hier nie liegen.
/// </summary>
public sealed class BankMoveBundle
{
    private sealed record Kept(string Moves, string Protected);
    private volatile Kept? _kept;

    /// <param name="moves">Kennung genau dieser Umsätze in dieser Reihenfolge. Sie ändern sich nie, es kommen nur welche dazu oder fallen weg.</param>
    public string? Of(string moves) => _kept is { } kept && kept.Moves == moves ? kept.Protected : null;

    public void Keep(string moves, string protectedDetails) => _kept = new(moves, protectedDetails);
    public void Drop() => _kept = null;
}
