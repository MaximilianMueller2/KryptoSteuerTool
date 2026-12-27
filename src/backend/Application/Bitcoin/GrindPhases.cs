namespace KryptoSteuer.Application.Bitcoin;

/// <summary>Eine längere Korrektur von Bitcoin im Bullenmarkt und was der Coin dabei tat. Veränderungen als Anteil, z. B. -0,4.</summary>
/// <param name="From">Tag des Bitcoin-Hochs davor.</param>
/// <param name="To">Tag, an dem Bitcoin dieses Hoch wieder überbot, sonst heute.</param>
/// <param name="Open">Die Korrektur läuft noch.</param>
/// <param name="Bitcoin">Tiefster Stand von Bitcoin gegenüber dem Beginn.</param>
/// <param name="Coin">Tiefster Stand des Coins gegenüber dem Beginn.</param>
/// <param name="CoinAfter">Stand des Coins am Ende gegenüber dem Beginn: Bitcoin steht dann wieder am Hoch.</param>
public sealed record GrindSpell(DateOnly From, DateOnly To, bool Open, double Bitcoin, double Coin, double CoinAfter);

/// <summary>Die nächste solche Phase nach den Verläufen der Prognose.</summary>
/// <param name="Chance">Anteil der Verläufe, in denen sie binnen <paramref name="Within"/> Tagen beginnt.</param>
/// <param name="Coin">Tiefster Stand des Coins: Viertel, Mitte, Dreiviertel der Verläufe, der tiefste zuerst.</param>
/// <param name="Days">Dauer in Tagen, ebenso.</param>
public sealed record GrindAhead(double Chance, int Within, IReadOnlyList<double> Coin, IReadOnlyList<int> Days);

/// <summary>Zermürbende Phasen: Bitcoin korrigiert im Bullenmarkt, und Altcoins fallen tiefer und brauchen länger.</summary>
/// <param name="Phase">Bitcoins heutige Phase, seit <paramref name="Since"/>.</param>
/// <param name="FromHigh">Abstand von Bitcoin zum Hoch seines Anstiegs.</param>
public sealed record GrindView(TrendPhase Phase, DateOnly Since, double FromHigh, IReadOnlyList<GrindSpell> Past, GrindAhead? Next);

public static class GrindPhases
{
    /// <summary>Kürzere Rücksetzer steckten Altcoins meist weg.</summary>
    public const int MinDays = 30;
    public const int Within = 730;

    public readonly record struct Spell(int From, int To, bool Open);

    /// <summary>Korrekturen, die nicht in einen Bärenmarkt mündeten; Stellen in der Reihe.</summary>
    public static List<Spell> Find(IReadOnlyList<PhaseTracker> phases)
    {
        var found = new List<Spell>();
        for (var i = 1; i < phases.Count; i++)
            if (phases[i - 1].Now == TrendPhase.Correction && phases[i].Now == TrendPhase.Rise) Add(phases[i - 1].HighAt, i, false);
        if (phases.Count > 0 && phases[^1].Now == TrendPhase.Correction) Add(phases[^1].HighAt, phases.Count - 1, true);
        return found;

        void Add(int from, int to, bool open)
        {
            if (to - from >= MinDays) found.Add(new(from, to, open));
        }
    }

    public static GrindView? Build(double[] logs, DateOnly start, BitcoinLead lead, BitcoinLead.Led led)
    {
        var (phases, shift) = (lead.Phases, start.DayNumber - lead.Start.DayNumber);
        var now = phases[led.Day];
        var since = led.Day;
        while (since > 0 && phases[since - 1].Now == now.Now) since--;
        var spells = Find(phases.Take(led.Day + 1).ToArray()).Where(s => s.From >= shift && s.To - shift < logs.Length).Select(s =>
        {
            var (from, to) = (s.From - shift, s.To - shift);
            double Lowest(IReadOnlyList<double> of, int a, int b) => Enumerable.Range(a, b - a + 1).Min(i => of[i]) - of[a];
            return new GrindSpell(start.AddDays(from), start.AddDays(to), s.Open, Change(Lowest(lead.Logs, s.From, s.To)), Change(Lowest(logs, from, to)), Change(logs[to] - logs[from]));
        }).ToArray();
        return new(now.Now, lead.Start.AddDays(since), Change(lead.Logs[led.Day] - now.High), spells, Ahead(led, now, lead.Logs[led.Day]));
    }

    /// <summary>Erste neue Korrektur je Verlauf, die mindestens <see cref="MinDays"/> dauert und nicht in einen Bärenmarkt mündet.</summary>
    public static GrindAhead? Ahead(BitcoinLead.Led led, PhaseTracker phase, double price)
    {
        var next = led.Bitcoin.Select((b, r) => First(b, led.Paths[r], phase, price)).OfType<(double Coin, int Days)>().ToArray();
        if (next.Length == 0 || next.Length < led.Paths.Length / 20) return null;
        var (coins, days) = (next.Select(n => n.Coin).Order().ToArray(), next.Select(n => (double)n.Days).Order().ToArray());
        return new(next.Length / (double)led.Paths.Length, Within, [.. new[] { 0.25, 0.5, 0.75 }.Select(q => Change(PriceOutlook.Quantile(coins, q)))], [.. new[] { 0.25, 0.5, 0.75 }.Select(q => (int)PriceOutlook.Quantile(days, q))]);
    }

    private static (double Coin, int Days)? First(float[] bitcoin, float[] coin, PhaseTracker phase, double price)
    {
        var (high, entered) = (-1, -1);
        for (var d = 0; d < bitcoin.Length; d++)
        {
            var before = phase.Now;
            phase.Add(price + bitcoin[d]);
            if (phase.Now == TrendPhase.Rise)
            {
                if (before == TrendPhase.Correction && entered >= 0 && d - high >= MinDays) return (Enumerable.Range(high, d - high + 1).Min(i => coin[i]) - coin[high], d - high);
                if (price + bitcoin[d] >= phase.High) high = d;
            }
            else if (before == TrendPhase.Rise && phase.Now == TrendPhase.Correction && high >= 0)
            {
                if (d >= Within) return null;
                entered = d;
            }
        }

        return null;
    }

    private static double Change(double log) => Math.Exp(log) - 1;
}
