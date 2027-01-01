using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KryptoSteuer.Application.Bitcoin;

/// <summary>
/// Rückrechnung zu einer Kursreihe. Sie kostet am meisten Zeit und ändert sich nur mit einem neuen Tag, nicht mit jedem neuen Kurs. Deshalb übersteht sie auch einen Neustart (<see cref="ICalculationStore"/>).
/// </summary>
public sealed class OutlookHistory
{
    /// <summary>
    /// Jüngere Werte der Einflüsse und von Bitcoin kennt keine geprüfte Prognose: Die letzte liegt 30 Tage zurück, und sie weiß nur, was damals bekannt war (Test). Ändert sich so ein Wert, gilt die Rückrechnung weiter.
    /// </summary>
    public const int UnusedDays = 28;

    internal IReadOnlyList<PriceOutlook.Checked> Walk { get; init; } = [];
    internal (int[,] Hits, int[] Count) Dips { get; init; }
    internal IReadOnlyDictionary<string, ScenarioRecord> Scenarios { get; init; } = new Dictionary<string, ScenarioRecord>();
    internal (OutlookComparison? Comparison, IReadOnlyList<PriceOutlook.Checked> Mix, IReadOnlyList<PriceOutlook.Checked> Cycle) Compared { get; init; }

    private static readonly JsonSerializerOptions Json = new() { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };

    /// <param name="Hits">Zeile für Zeile: je Zeitraum alle Chancen.</param>
    private sealed record Stored(IReadOnlyList<PriceOutlook.Checked> Walk, int[] Hits, int[] Count, IReadOnlyDictionary<string, ScenarioRecord> Scenarios, OutlookComparison? Comparison, IReadOnlyList<PriceOutlook.Checked> Mix, IReadOnlyList<PriceOutlook.Checked> Cycle);

    public string Write() => JsonSerializer.Serialize(new Stored(Walk, [.. Dips.Hits.Cast<int>()], Dips.Count, Scenarios, Compared.Comparison, Compared.Mix, Compared.Cycle), Json);

    /// <returns><c>null</c>, wenn sich der Text nicht lesen lässt; dann rechnet die App neu.</returns>
    public static OutlookHistory? Read(string json)
    {
        try
        {
            if (JsonSerializer.Deserialize<Stored>(json, Json) is not { Walk: not null, Hits: not null, Count.Length: > 0, Scenarios: not null, Mix: not null, Cycle: not null } s || s.Hits.Length % s.Count.Length != 0) return null;
            var hits = new int[s.Count.Length, s.Hits.Length / s.Count.Length];
            for (var i = 0; i < s.Hits.Length; i++) hits[i / hits.GetLength(1), i % hits.GetLength(1)] = s.Hits[i];
            return new() { Walk = s.Walk, Dips = (hits, s.Count), Scenarios = s.Scenarios, Compared = (s.Comparison, s.Mix, s.Cycle) };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Kennung aller Angaben, aus denen die Rückrechnung eines Coins entsteht, samt der Fassung des Programms: Mit geänderten Regeln wird neu gerechnet.</summary>
    /// <param name="closes">Der laufende Tag zählt nicht mit.</param>
    /// <param name="shared">Kennung der Marktreihen, siehe <see cref="InputsOf(IEnumerable{IReadOnlyList{SeriesPoint}}, double[], DateOnly, string)"/>.</param>
    public static string InputsOf(string symbol, DateOnly start, double[] closes, string shared)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encoding.UTF8.GetBytes($"{typeof(OutlookHistory).Module.ModuleVersionId}|{symbol}|{start.DayNumber}|{closes.Length}|{shared}|"));
        Append(hash, closes.AsSpan(0, Math.Max(0, closes.Length - 1)));
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    /// <summary>Kennung der Reihen, die alle Coins teilen.</summary>
    /// <param name="group">Wie viele Coins in den gemeinsamen Durchschnitt eingehen.</param>
    public static string InputsOf(IEnumerable<IReadOnlyList<SeriesPoint>> series, double[] bitcoin, DateOnly bitcoinStart, string group)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        // Als Zahl: Ohne gespeicherte Kurse läge der Tag vor Beginn des Kalenders.
        var until = bitcoinStart.DayNumber + bitcoin.Length - 1 - UnusedDays;
        hash.AppendData(Encoding.UTF8.GetBytes($"{bitcoinStart.DayNumber}|{group}|"));
        Append(hash, bitcoin.AsSpan(0, Math.Max(0, bitcoin.Length - UnusedDays)));
        foreach (var points in series)
        {
            var values = new double[points.Count * 2];
            var count = 0;
            foreach (var p in points.Where(p => p.Day.DayNumber <= until)) (values[count++], values[count++]) = (p.Day.DayNumber, (double)p.Value);
            hash.AppendData(BitConverter.GetBytes(count));
            Append(hash, values.AsSpan(0, count));
        }

        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private static void Append(IncrementalHash hash, ReadOnlySpan<double> values)
    {
        var bytes = new byte[values.Length * sizeof(double)];
        for (var i = 0; i < values.Length; i++) BinaryPrimitives.WriteDoubleLittleEndian(bytes.AsSpan(i * sizeof(double)), values[i]);
        hash.AppendData(bytes);
    }
}

/// <summary>Aufwendige Rechnungen aus öffentlichen Marktdaten, die einen Neustart überstehen. Nichts davon hängt am Nutzer.</summary>
public interface ICalculationStore
{
    /// <returns><c>null</c>, wenn nichts gespeichert ist oder es aus anderen Angaben entstand.</returns>
    Task<string?> ReadAsync(string key, string inputs, CancellationToken cancellationToken);

    /// <summary>Ersetzt, was unter dem Namen steht.</summary>
    Task SaveAsync(string key, string inputs, string result, CancellationToken cancellationToken);
}
