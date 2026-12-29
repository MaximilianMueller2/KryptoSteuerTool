namespace KryptoSteuer.Application.Exchanges;

/// <summary>Vergleicht Börsen-Salden mit dem aus den Buchungen berechneten Bestand.</summary>
public static class BalanceReconciler
{
    public const decimal AbsoluteTolerance = 0.00000001m;
    public const decimal RelativeTolerance = 0.000001m;

    public static IReadOnlyList<BalanceMismatch> Compare(
        IReadOnlyDictionary<string, decimal> exchange, IReadOnlyDictionary<string, decimal> computed)
    {
        var symbols = exchange.Keys.Concat(computed.Keys).Distinct(StringComparer.OrdinalIgnoreCase);
        var result = new List<BalanceMismatch>();

        foreach (var symbol in symbols.OrderBy(s => s, StringComparer.OrdinalIgnoreCase))
        {
            var onExchange = Lookup(exchange, symbol);
            var holding = Lookup(computed, symbol);
            var tolerance = Math.Max(AbsoluteTolerance, RelativeTolerance * Math.Abs(onExchange));
            if (Math.Abs(onExchange - holding) > tolerance)
                result.Add(new BalanceMismatch(symbol, onExchange, holding));
        }

        return result;
    }

    private static decimal Lookup(IReadOnlyDictionary<string, decimal> map, string symbol) =>
        map.FirstOrDefault(kv => string.Equals(kv.Key, symbol, StringComparison.OrdinalIgnoreCase)).Value;
}
