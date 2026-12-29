namespace KryptoSteuer.Application.Finance.Advice;

/// <summary>Wann das Geld gebraucht wird: unter 3, 3 bis 7, 7 bis 15 oder über 15 Jahren.</summary>
public enum Horizon { Short, Middle, Long, VeryLong }

/// <summary>Was jemand täte, wenn ein Viertel weg wäre.</summary>
public enum Reaction { SellAll, SellSome, Wait, BuyMore }

/// <summary>Größter Rückschlag, den jemand aushielte: keiner, 10, 20, 35 oder 50 %.</summary>
public enum Bearable { Nothing, Tenth, Fifth, Third, Half }

public enum Experience { Nothing, Some, Years }

/// <summary>Wie sicher das Einkommen ist.</summary>
public enum Steadiness { Shaky, Solid, Safe }

public sealed record RiskAnswers(Horizon Horizon, Reaction Reaction, Bearable Bearable, Experience Experience, Steadiness Income);

public enum RiskQuestion { Horizon, Reaction, Bearable, Experience, Income }

/// <summary>Stufen der Aufteilung, von sicher bis schwankend.</summary>
public enum MixLevel { Savings, Cautious, Balanced, Growth, Bold }

/// <param name="Suggested">Aus den Antworten; <c>null</c>, solange keine da sind.</param>
/// <param name="Limits">Antworten, die eine höhere Stufe verhindern.</param>
/// <param name="Own">Selbst gewählt; geht vor.</param>
public sealed record ProfileView(RiskAnswers? Answers, MixLevel? Suggested, IReadOnlyList<RiskQuestion> Limits, MixLevel? Own)
{
    public MixLevel? Level => Own ?? Suggested;
}

/// <summary>Die vorsichtigste Antwort bestimmt die Stufe: Wer in zwei Jahren ein Haus kauft, dem hilft Gelassenheit nicht. Reine Funktion, die Zuordnung ist gesetzt.</summary>
public static class RiskProfile
{
    public static ProfileView Of(RiskAnswers? a, MixLevel? own)
    {
        if (a is null) return new(null, null, [], own);
        (RiskQuestion Question, MixLevel Most)[] most =
        [
            (RiskQuestion.Horizon, a.Horizon switch { Horizon.Short => MixLevel.Savings, Horizon.Middle => MixLevel.Cautious, Horizon.Long => MixLevel.Growth, _ => MixLevel.Bold }),
            (RiskQuestion.Reaction, a.Reaction switch { Reaction.SellAll => MixLevel.Cautious, Reaction.SellSome => MixLevel.Balanced, _ => MixLevel.Bold }),
            (RiskQuestion.Bearable, (MixLevel)a.Bearable),
            (RiskQuestion.Experience, a.Experience switch { Experience.Nothing => MixLevel.Balanced, Experience.Some => MixLevel.Growth, _ => MixLevel.Bold }),
            (RiskQuestion.Income, a.Income switch { Steadiness.Shaky => MixLevel.Balanced, Steadiness.Solid => MixLevel.Growth, _ => MixLevel.Bold }),
        ];
        var level = most.Min(m => m.Most);
        return new(a, level, level == MixLevel.Bold ? [] : [.. most.Where(m => m.Most == level).Select(m => m.Question)], own);
    }
}
