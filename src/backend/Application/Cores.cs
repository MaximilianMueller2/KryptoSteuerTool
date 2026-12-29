namespace KryptoSteuer.Application;

/// <summary>
/// So viele Kerne nutzt eine große Rechnung höchstens. Auf allen Kernen eines Rechners wäre sie nur wenig früher fertig, kostete aber gemessen die Hälfte mehr Rechenzeit (siehe docs/07-betrieb.md) und nähme anderen
/// Programmen die Luft.
/// </summary>
public static class Cores
{
    public static readonly int Most = Math.Min(4, Environment.ProcessorCount);
    public static readonly ParallelOptions Options = new() { MaxDegreeOfParallelism = Most };

    /// <summary>Verteilt auf höchstens <see cref="Most"/> Kerne; die Reihenfolge bleibt.</summary>
    public static ParallelQuery<T> Spread<T>(this IEnumerable<T> source) => source.AsParallel().AsOrdered().WithDegreeOfParallelism(Most);
}
