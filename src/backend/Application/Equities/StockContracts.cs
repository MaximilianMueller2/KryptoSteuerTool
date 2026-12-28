using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Application.Equities;

/// <summary>Gehört ein Terminkontrakt wirklich zu dieser Aktie? Reine Funktionen.</summary>
public static class StockContracts
{
    /// <summary>So weit darf der Kontrakt vom Tageskurs der Fondsdatei abweichen; sonst meint das Kürzel dort etwas anderes.</summary>
    private const decimal SameStock = 0.06m;

    /// <summary>„BRK B“ heißt an der Börse für Kontrakte „BRKB“.</summary>
    public static string SymbolOf(EquityRef equity) => new([.. equity.Ticker.Where(char.IsLetterOrDigit)]);

    /// <summary>Vergleicht den Kontrakt mit dem Tageskurs der Fondsdatei, bevor er zählt.</summary>
    public static bool Fits(IReadOnlyList<SeriesPoint> closes, EquityRef equity) =>
        equity.PriceUsd is > 0 and var price && closes.LastOrDefault(p => p.Day <= equity.Day && p.Day >= equity.Day.AddDays(-4)) is { Value: > 0 } same && Math.Abs(same.Value / price - 1) <= SameStock;
}
