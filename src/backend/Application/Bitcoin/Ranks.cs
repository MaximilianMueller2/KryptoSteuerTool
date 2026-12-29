using System.Buffers;
using System.Numerics;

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

            var pivot = Middle(v[0], v[v.Length / 2], v[^1]);
            var (i, j) = (0, v.Length - 1);
            while (i <= j)
            {
                while (v[i] < pivot) i++;
                while (v[j] > pivot) j--;
                if (i > j) break;
                (v[i], v[j]) = (v[j], v[i]);
                i++;
                j--;
            }

            // Links steht nichts Größeres, rechts nichts Kleineres als dazwischen.
            var (left, right) = (0, 0);
            while (left < ranks.Length && ranks[left] - offset <= j) left++;
            while (right < ranks.Length && ranks[right] - offset < i) right++;
            Place(v[..(j + 1)], ranks[..left], offset, rounds);
            v = v[i..];
            ranks = ranks[right..];
            offset += i;
        }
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
