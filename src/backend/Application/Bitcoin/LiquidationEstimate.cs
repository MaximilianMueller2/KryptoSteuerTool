namespace KryptoSteuer.Application.Bitcoin;

/// <summary>Eine Stunde am Terminmarkt: Kursspanne und offene Kontrakte (in BTC) am Ende der Stunde.</summary>
public sealed record OpenInterestHour(DateTimeOffset AtUtc, double Low, double High, double Close, double OpenInterest);

public sealed record LiquidationLevel(double From, double To, double LongUsd, double ShortUsd);

public sealed record LeverageShare(int Factor, double Share);

public sealed record LiquidationView(
    double Price, DateTimeOffset FromUtc, DateTimeOffset ToUtc, IReadOnlyList<LiquidationLevel> Levels, IReadOnlyList<LeverageShare> Leverages)
{
    /// <summary>Marktphase; <c>null</c>, solange 200 Tage Kurse fehlen. Dann gibt es auch keine <see cref="Targets"/>.</summary>
    public MarketPhase? Phase { get; init; }
    public IReadOnlyList<LiquidationTarget> Targets { get; init; } = [];
}

/// <summary>
/// Schätzung, wo gehebelte Positionen zwangsweise geschlossen würden. Wo Positionen wirklich liegen, veröffentlicht keine Börse. Annahmen:
/// Steigt das offene Interesse, wurden zum mittleren Kurs der Stunde Positionen eröffnet, je Kontrakt eine Long- und eine Short-Seite, verteilt auf
/// übliche Hebel (<see cref="Leverages"/>). Sinkt es, schließen alle anteilig. Hat der Kurs eine Schwelle berührt, ist sie erledigt.
/// </summary>
public static class LiquidationEstimate
{
    public static readonly IReadOnlyList<LeverageShare> Leverages = [new(10, 0.4), new(25, 0.3), new(50, 0.2), new(100, 0.1)];

    /// <summary>Erhaltungsmarge der kleinsten Positionsgröße.</summary>
    public const double MaintenanceMargin = 0.004;

    /// <summary>Breite einer Stufe im Verhältnis zum aktuellen Kurs.</summary>
    public const double Step = 0.005;

    private sealed record Position(double Level, bool Long)
    {
        public double Usd { get; set; }
    }

    public static LiquidationView? Calculate(IReadOnlyList<OpenInterestHour> hours)
    {
        if (hours.Count < 2) return null;
        var open = new List<Position>();
        for (var i = 1; i < hours.Count; i++)
        {
            var (hour, before) = (hours[i], hours[i - 1].OpenInterest);
            open.RemoveAll(p => p.Long ? hour.Low <= p.Level : hour.High >= p.Level);
            var change = hour.OpenInterest - before;
            if (change < 0 && before > 0)
                foreach (var p in open) p.Usd *= hour.OpenInterest / before;
            if (change <= 0) continue;
            var entry = (hour.Low + hour.High + hour.Close) / 3;
            foreach (var l in Leverages)
            {
                var distance = 1d / l.Factor - MaintenanceMargin;
                open.Add(new Position(entry * (1 - distance), true) { Usd = change * entry * l.Share });
                open.Add(new Position(entry * (1 + distance), false) { Usd = change * entry * l.Share });
            }
        }

        var price = hours[^1].Close;
        var width = price * Step;
        // Schwellen auf der falschen Seite des Kurses (Kurs lief ohne Berührung der Stundenspanne vorbei) gibt es nicht mehr.
        var levels = open.Where(p => p.Long ? p.Level < price : p.Level > price)
            .GroupBy(p => (int)Math.Floor((p.Level - price) / width)).OrderBy(g => g.Key)
            .Select(g => new LiquidationLevel(price + g.Key * width, price + (g.Key + 1) * width, g.Where(p => p.Long).Sum(p => p.Usd), g.Where(p => !p.Long).Sum(p => p.Usd)))
            .ToArray();
        return new LiquidationView(price, hours[0].AtUtc, hours[^1].AtUtc, levels, Leverages);
    }
}
