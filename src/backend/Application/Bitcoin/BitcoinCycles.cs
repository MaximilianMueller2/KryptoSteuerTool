namespace KryptoSteuer.Application.Bitcoin;

/// <summary>Hoch oder Tief eines Zyklus; <paramref name="Confirmed"/> = nach den Regeln in <see cref="BitcoinCycles"/> abgeschlossen.</summary>
public sealed record CycleExtreme(DateOnly Day, double Price, bool IsTop, bool Confirmed);

public sealed record DayRange(int Min, int Max);

public sealed record DateRange(DateOnly From, DateOnly To);

/// <summary>Bisherige Abstände und was sie, einfach fortgeschrieben, für den nächsten Zyklus hießen.</summary>
public sealed record CycleTheory(DayRange? HalvingToTop, DayRange? TopToLow, DateOnly NextHalving, DateRange? NextLow, DateRange? NextTop);

/// <summary>Vierjahreszyklus: Hochs, Tiefs und Halvings.</summary>
public static class BitcoinCycles
{
    public static readonly IReadOnlyList<DateOnly> Halvings = [new(2012, 11, 28), new(2016, 7, 9), new(2020, 5, 11), new(2024, 4, 20)];

    /// <summary>Geschätzt: vier Jahre nach dem letzten; der genaue Tag hängt von der Blockzeit ab.</summary>
    public static DateOnly NextHalving => Halvings[^1].AddYears(4);

    /// <summary>Ein Hoch ist bestätigt, sobald der Kurs um drei Viertel gefallen ist; alle bisherigen Bärenmärkte erreichten das.</summary>
    public const double TopDrop = 0.75;

    /// <summary>Ein Tief ist bestätigt, sobald der Kurs das 2,5-Fache erreicht.</summary>
    public const double LowRise = 2.5;

    /// <summary>Ab diesem Rückgang gilt das letzte Hoch als vorläufiges Zyklushoch.</summary>
    public const double ProvisionalDrop = 0.3;

    public static IReadOnlyList<CycleExtreme> Extremes(IReadOnlyList<double> closes, DateOnly start)
    {
        var result = new List<CycleExtreme>();
        if (closes.Count == 0) return result;
        CycleExtreme At(int i, bool top, bool confirmed) => new(start.AddDays(i), closes[i], top, confirmed);

        int candidate = 0, last = closes.Count - 1;
        var seekTop = true;
        for (var i = 1; i < closes.Count; i++)
        {
            if (seekTop ? closes[i] > closes[candidate] : closes[i] < closes[candidate]) candidate = i;
            else if (seekTop ? closes[i] <= closes[candidate] * (1 - TopDrop) : closes[i] >= closes[candidate] * LowRise)
            {
                result.Add(At(candidate, seekTop, true));
                seekTop = !seekTop;
                // Seit dem Umkehrpunkt kann es schon einen extremeren Wert gegeben haben.
                candidate = i;
            }
        }

        if (!seekTop) result.Add(At(candidate, false, false));
        else if (result.Count > 0 && closes[last] <= closes[candidate] * (1 - ProvisionalDrop))
        {
            result.Add(At(candidate, true, false));
            var low = candidate;
            for (var i = candidate; i <= last; i++) if (closes[i] < closes[low]) low = i;
            result.Add(At(low, false, false));
        }

        return result;
    }

    public static CycleTheory Theory(IReadOnlyList<CycleExtreme> extremes)
    {
        List<int> toTop = [], toLow = [];
        for (var i = 0; i < extremes.Count; i++)
        {
            var top = extremes[i];
            var halving = Halvings.LastOrDefault(h => h < top.Day);
            if (!top.IsTop || halving == default) continue;
            // Auch ein vorläufiges Hoch zählt für den Abstand zum Halving nicht mit: Es könnte noch überboten werden.
            if (top.Confirmed) toTop.Add(top.Day.DayNumber - halving.DayNumber);
            if (i + 1 < extremes.Count && extremes[i + 1].Confirmed) toLow.Add(extremes[i + 1].Day.DayNumber - top.Day.DayNumber);
        }

        DayRange? tops = toTop.Count > 0 ? new(toTop.Min(), toTop.Max()) : null, lows = toLow.Count > 0 ? new(toLow.Min(), toLow.Max()) : null;
        var lastTop = extremes.LastOrDefault(e => e.IsTop);
        var lowOpen = lastTop is not null && !extremes.Any(e => !e.IsTop && e.Confirmed && e.Day > lastTop.Day);
        return new CycleTheory(tops, lows, NextHalving,
            lowOpen && lows is not null ? new(lastTop!.Day.AddDays(lows.Min), lastTop.Day.AddDays(lows.Max)) : null,
            tops is not null ? new(NextHalving.AddDays(tops.Min), NextHalving.AddDays(tops.Max)) : null);
    }
}
