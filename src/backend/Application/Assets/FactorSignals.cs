namespace KryptoSteuer.Application.Assets;

/// <summary>Die üblichen Signale der Fach-Indikatoren. Die Schwellen sind die gebräuchlichen und nicht an der Vergangenheit ausgesucht.</summary>
public static class FactorSignals
{
    private const int StockSplit = 2011, GoodSplit = 1998, PositionSplit = 2007, DollarSplit = 2016;

    public static readonly IReadOnlyList<FactorSignal> Stocks =
    [
        Over("buffett-high", Factor.Buffett, false, 80, StockSplit, Factor.BuffettRank),
        Over("cape-high", Factor.Cape, false, 80, StockSplit, Factor.CapeRank),
        Under("premium-low", Factor.Premium, false, 20, StockSplit, Factor.PremiumRank),
        Over("dividend-high", Factor.Dividend, true, 80, StockSplit, Factor.DividendRank),
        Over("vix-high", Factor.Vix, true, 30, StockSplit),
        Under("vix-low", Factor.Vix, false, 13, StockSplit),
        Over("spread-jump", Factor.Spread, false, 0.5, StockSplit, Factor.SpreadJump),
        Under("mood-fear", Factor.Mood, true, 20, StockSplit),
        Over("mood-greed", Factor.Mood, false, 80, StockSplit),
        Under("curve-inverted", Factor.Curve, false, 0, StockSplit),
        Under("yields-falling", Factor.Yield, true, 0, StockSplit, Factor.YieldChange),
        Under("rates-falling", Factor.ShortRate, true, -0.25, StockSplit, Factor.ShortRateChange),
        Over("inflation-high", Factor.Inflation, false, 4, StockSplit),
        AtLeast("sahm", Factor.Sahm, false, 0.5, StockSplit),
    ];

    public static readonly IReadOnlyList<FactorSignal> Goods =
    [
        Under("real-low", Factor.RealPrice, true, 0, GoodSplit),
        Under("real-deep", Factor.RealPrice, true, -20, GoodSplit),
        Over("real-high", Factor.RealPrice, false, 50, GoodSplit),
        Under("cot-low", Factor.Positions, true, 10, PositionSplit, Factor.PositionIndex),
        Over("cot-high", Factor.Positions, false, 90, PositionSplit, Factor.PositionIndex),
        Under("real-yield-falling", Factor.RealYield, true, 0, GoodSplit, Factor.RealYieldChange, ["gold", "silver", "platinum"]),
        Under("dollar-falling", Factor.Dollar, true, 0, DollarSplit, Factor.DollarChange),
        Over("inflation-rising", Factor.Inflation, true, 0, GoodSplit, Factor.InflationChange),
    ];

    /// <summary>Signale, die heute bestehen.</summary>
    public static IReadOnlyList<string> Active(IReadOnlyList<FactorSignal> signals, string asset, IReadOnlyList<Factor> factors, DateOnly today)
    {
        var now = FactorMath.Beside(new([today], [1], 5, new Dictionary<string, double?[]>()), factors);
        return [.. signals.Where(s => s.For(asset) && s.Signal.Active(now, 0) is true).Select(s => s.Signal.Id)];
    }

    /// <summary>Zeugnis jedes Signals, wie bei den Trend-Signalen.</summary>
    public static IReadOnlyList<SignalRecord> Records(IReadOnlyList<FactorSignal> signals, IReadOnlyList<(string Asset, TrendLines Lines)> markets) =>
        [.. signals.Select(s => SignalRecords.Calculate([s.Signal], [.. markets.Where(m => s.For(m.Asset)).Select(m => m.Lines)], s.Split, exact: true)[0])];

    /// <summary>Dasselbe für einen einzelnen Wert.</summary>
    public static IReadOnlyList<OwnRecord> Own(IReadOnlyList<FactorSignal> signals, string asset, TrendLines lines) =>
        [.. signals.Where(s => s.For(asset)).Select(s =>
        {
            var halves = SignalRecords.Calculate([s.Signal], [lines], s.Split)[0].Halves;
            return new OwnRecord(s.Signal.Id, Gain(halves[0]), Gain(halves[1]));
        })];

    private static double? Gain(SignalHalf half) => half.Markets == 0 ? null : half.Gain;

    /// <param name="source">Reihe, an der gemessen wird, falls es nicht der gezeigte Wert selbst ist.</param>
    private static FactorSignal Under(string id, string indicator, bool up, double level, int split, string? source = null, IReadOnlyList<string>? only = null) => Of(id, indicator, up, level, split, source, only, v => v < level);
    private static FactorSignal Over(string id, string indicator, bool up, double level, int split, string? source = null) => Of(id, indicator, up, level, split, source, null, v => v > level);
    private static FactorSignal AtLeast(string id, string indicator, bool up, double level, int split) => Of(id, indicator, up, level, split, null, null, v => v >= level);

    private static FactorSignal Of(string id, string indicator, bool up, double level, int split, string? source, IReadOnlyList<string>? only, Func<double, bool> hits) =>
        new(new(id, indicator, up, level, (l, i) => l.At(source ?? indicator, i) is { } v ? hits(v) : null), split, only);
}
