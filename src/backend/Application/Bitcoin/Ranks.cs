using System.Buffers;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace KryptoSteuer.Application.Bitcoin;

/// <summary>
/// Werte an festen Plätzen der Rangfolge. Für eine Mitte oder eine Spanne muss nicht alles sortiert sein; nur die gebrauchten Plätze zu suchen, kostet etwa ein Fünftel der Zeit und ergibt
/// genau dieselben Werte. Die Prognose fragt das je Tag für tausende Verläufe.
/// </summary>
public static class Ranks
{
    /// <summary>So kurze Stücke sortiert die Laufzeit schneller.</summary>
    private const int Small = 24;

    /// <summary>So viele Tage liegen in einer Speicherzeile des Prozessors nebeneinander.</summary>
    private const int Block = 16;

    /// <summary>Ab so vielen Werten lohnt es, den Teiler aus einer Stichprobe zu wählen.</summary>
    private const int Sampled = 200;

    /// <summary>Ordnet so um, dass an jedem Platz aus <paramref name="ranks"/> der Wert steht, der dort nach dem Sortieren stünde.</summary>
    /// <param name="ranks">Aufsteigend; doppelte sind erlaubt.</param>
    public static void Place<T>(Span<T> values, ReadOnlySpan<int> ranks) where T : unmanaged, IComparisonOperators<T, T, bool> =>
        Place(values, ranks, 0, 2 * BitOperations.Log2((uint)values.Length + 1));

    private static void Place<T>(Span<T> v, ReadOnlySpan<int> ranks, int offset, int rounds) where T : unmanaged, IComparisonOperators<T, T, bool>
    {
        while (ranks.Length > 0 && v.Length > 1)
        {
            // Viele schlechte Teilungen hintereinander: Dann ist Sortieren sicher schnell genug.
            if (v.Length <= Small || rounds-- == 0)
            {
                v.Sort();
                return;
            }

            // Der Teiler liegt möglichst nah am mittleren gesuchten Platz; so fällt je Durchgang am meisten weg.
            var pivot = v.Length >= Sampled ? Sample(v, ranks[ranks.Length / 2] - offset) : Middle(v[0], v[v.Length / 2], v[^1]);
            // Links steht danach nur Kleineres. Ist da nichts, kommen die kleinsten Werte selbst nach vorn, sonst ginge es nicht voran.
            var cut = Split(v, pivot, orEqual: false);
            var smallest = cut == 0;
            if (smallest) cut = Split(v, pivot, orEqual: true);
            var left = 0;
            while (left < ranks.Length && ranks[left] - offset < cut) left++;
            if (!smallest) Place(v[..cut], ranks[..left], offset, rounds);
            v = v[cut..];
            ranks = ranks[left..];
            offset += cut;
        }
    }

    /// <summary>Stellt alle Werte unter dem Teiler (mit <paramref name="orEqual"/> auch gleiche) nach vorn und nennt ihre Zahl. Ohne Verzweigung: Bei zufälligen Werten rät der Prozessor sonst jedes zweite Mal falsch.</summary>
    private static int Split<T>(Span<T> v, T pivot, bool orEqual) where T : unmanaged, IComparisonOperators<T, T, bool>
    {
        ref var first = ref MemoryMarshal.GetReference(v);
        var count = 0;
        for (var i = 0; i < v.Length; i++)
        {
            var value = Unsafe.Add(ref first, i);
            Unsafe.Add(ref first, i) = Unsafe.Add(ref first, count);
            Unsafe.Add(ref first, count) = value;
            var less = orEqual ? value <= pivot : value < pivot;
            count += Unsafe.BitCast<bool, byte>(less);
        }

        return count;
    }

    /// <summary>Wert einer kleinen Stichprobe, der etwa beim gesuchten Platz liegt.</summary>
    private static T Sample<T>(Span<T> v, int rank) where T : unmanaged, IComparisonOperators<T, T, bool>
    {
        Span<T> sample = stackalloc T[15];
        var step = v.Length / sample.Length;
        for (var i = 0; i < sample.Length; i++) sample[i] = v[i * step + step / 2];
        sample.Sort();
        return sample[Math.Clamp((int)((long)rank * sample.Length / v.Length), 1, sample.Length - 2)];
    }

    private static T Middle<T>(T a, T b, T c) where T : unmanaged, IComparisonOperators<T, T, bool> => a < b ? b < c ? b : a < c ? c : a : a < c ? a : b < c ? c : b;

    /// <summary>Wert in der Mitte der Rangfolge; ordnet <paramref name="values"/> um.</summary>
    public static T Median<T>(Span<T> values) where T : unmanaged, IComparisonOperators<T, T, bool>
    {
        Place(values, [values.Length / 2]);
        return values[values.Length / 2];
    }

    /// <summary>Je Tag die Werte aller Verläufe an den gefragten Plätzen.</summary>
    /// <param name="days">Stellen in den Verläufen, aufsteigend.</param>
    /// <param name="parallel">Auf mehrere Kerne verteilen; lohnt nur bei vielen Verläufen.</param>
    public static float[][] PerDay(IReadOnlyList<float[]> paths, IReadOnlyList<int> days, int[] ranks, bool parallel)
    {
        var result = new float[days.Count][];
        // Immer mehrere Tage zugleich aus jedem Verlauf holen: Einzeln gelesen, käme jeder Wert neu aus dem Arbeitsspeicher.
        var parts = (days.Count + Block - 1) / Block;
        if (parallel) Parallel.For(0, parts, Cores.Options, Fill);
        else for (var part = 0; part < parts; part++) Fill(part);
        return result;

        void Fill(int part)
        {
            var (from, count, runs) = (part * Block, Math.Min(Block, days.Count - part * Block), paths.Count);
            var buffer = ArrayPool<float>.Shared.Rent(count * runs);
            for (var run = 0; run < runs; run++)
            {
                var path = paths[run];
                for (var d = 0; d < count; d++) buffer[d * runs + run] = path[days[from + d]];
            }

            for (var d = 0; d < count; d++)
            {
                var column = buffer.AsSpan(d * runs, runs);
                Place(column, ranks);
                var found = result[from + d] = new float[ranks.Length];
                for (var r = 0; r < found.Length; r++) found[r] = column[ranks[r]];
            }

            ArrayPool<float>.Shared.Return(buffer);
        }
    }

    /// <summary>Mittlerer Wert aller Verläufe an jedem der ersten Tage.</summary>
    public static float[] Middles(IReadOnlyList<float[]> paths, int days, bool parallel) => [.. PerDay(paths, [.. Enumerable.Range(0, days)], [paths.Count / 2], parallel).Select(d => d[0])];
}
