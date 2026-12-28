using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Application.Risk;

/// <summary>
/// Rechnet die Prüfung der KI in den Tacho ein. Sie kennt Drohungen, Politik und Ereignisse, die keine Messreihe zeigt, ihre Trefferquote ist aber unbekannt. Deshalb zählt sie höchstens zu einem Drittel, verliert nach
/// einer Woche an Gewicht und fällt nach vier Wochen oder nach einem großen Kurssprung ganz weg. Gewicht und Fristen sind gesetzt, nicht gelernt. Reine Funktionen.
/// </summary>
public static class RiskBlend
{
    public const double MaxWeight = 1 / 3d;
    public const int EndsAfterDays = 28, FullDays = 7;

    /// <summary>Bewegten sich US-Aktien seit der Prüfung stärker, ging sie von einer anderen Lage aus.</summary>
    private const double Jump = 0.1;

    /// <summary>Nach einem Versuch, auch einem gescheiterten, wartet die App.</summary>
    private static readonly TimeSpan Pause = TimeSpan.FromHours(24);

    public static (ReviewState State, double Weight) Judge(DateTimeOffset created, double? levelThen, double? levelNow, DateTimeOffset now)
    {
        var age = (now - created).TotalDays;
        if (age >= EndsAfterDays) return (ReviewState.Old, 0);
        if (levelThen is > 0 and var then && levelNow is { } level && Math.Abs(level / then - 1) > Jump) return (ReviewState.Moved, 0);
        return (ReviewState.Active, MaxWeight * Math.Min(1, (EndsAfterDays - age) / (EndsAfterDays - FullDays)));
    }

    /// <summary>Mittelt Chancenverhältnisse statt Prozente: Zwischen 1 und 2 Prozent liegt so viel wie zwischen 10 und 20.</summary>
    public static double Mix(double app, double ai, double weight)
    {
        if (weight <= 0) return app;
        var mixed = (1 - weight) * Logit(app) + weight * Logit(ai);
        return 1 / (1 + Math.Exp(-mixed));

        static double Logit(double p) => Math.Log(Math.Clamp(p, 0.001, 0.999) / (1 - Math.Clamp(p, 0.001, 0.999)));
    }

    public static bool IsDue(RiskSettings settings, (ReviewState State, DateTimeOffset Created)? latest, DateTimeOffset now) =>
        settings.Weekly && !(settings.TriedAtUtc is { } tried && now - tried < Pause) && (latest is not { } l || l.State != ReviewState.Active || (now - l.Created).TotalDays >= FullDays);
}
