namespace KryptoSteuer.Application.Charting;

/// <summary>Kerze in USDT, das hier als US-Dollar gilt.</summary>
public readonly record struct Candle(DateTimeOffset At, double Open, double High, double Low, double Close, double Volume);

/// <param name="Id">Kürzel wie bei Börsen üblich: 1h, 4h, 1d, 1w.</param>
/// <param name="Study">So viele Kerzen je Coin gehen höchstens in die Rückrechnung ein.</param>
public sealed record Timeframe(string Id, TimeSpan Length, int Study)
{
    public static readonly IReadOnlyList<Timeframe> All =
        [new("1h", TimeSpan.FromHours(1), 17_000), new("4h", TimeSpan.FromHours(4), 14_000), new("1d", TimeSpan.FromDays(1), 5_000), new("1w", TimeSpan.FromDays(7), 1_000)];

    public static Timeframe? Of(string id) => All.FirstOrDefault(t => t.Id == id);
}

public interface ICandleSource
{
    /// <summary>Kerzen ab <paramref name="from"/>, älteste zuerst, die letzte läuft noch. Leer, wenn der Coin dort nicht gehandelt wird.</summary>
    /// <exception cref="HttpRequestException">Quelle nicht erreichbar.</exception>
    Task<IReadOnlyList<Candle>> GetAsync(string symbol, Timeframe timeframe, DateTimeOffset from, CancellationToken cancellationToken);
}

/// <summary>Kerzen auf logarithmischer Skala, damit gleiche Abstände gleiche Prozente bedeuten, samt durchschnittlicher Schwankung je Kerze.</summary>
public sealed class Series
{
    public const int AtrLength = 14;

    public Series(IReadOnlyList<Candle> candles)
    {
        Candles = candles;
        Count = candles.Count;
        (Open, High, Low, Close) = (Logs(c => c.Open), Logs(c => c.High), Logs(c => c.Low), Logs(c => c.Close));
        Atr = new double[Count];
        double sum = 0;
        double Range(int i) => i == 0 ? High[0] - Low[0] : Math.Max(High[i], Close[i - 1]) - Math.Min(Low[i], Close[i - 1]);
        for (var i = 0; i < Count; i++)
        {
            sum += Range(i) - (i >= AtrLength ? Range(i - AtrLength) : 0);
            Atr[i] = Math.Max(sum / Math.Min(i + 1, AtrLength), 1e-9);
        }

        double[] Logs(Func<Candle, double> of) => [.. candles.Select(c => Math.Log(of(c)))];
    }

    public IReadOnlyList<Candle> Candles { get; }
    public int Count { get; }
    public double[] Open { get; }
    public double[] High { get; }
    public double[] Low { get; }
    public double[] Close { get; }
    /// <summary>Average True Range über 14 Kerzen, logarithmisch.</summary>
    public double[] Atr { get; }

    public double Lowest(int from, int to)
    {
        var min = double.MaxValue;
        for (var i = Math.Max(0, from); i <= to; i++) min = Math.Min(min, Low[i]);
        return min;
    }

    public double Highest(int from, int to)
    {
        var max = double.MinValue;
        for (var i = Math.Max(0, from); i <= to; i++) max = Math.Max(max, High[i]);
        return max;
    }
}
