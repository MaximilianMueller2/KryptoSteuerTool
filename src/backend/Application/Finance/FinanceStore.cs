namespace KryptoSteuer.Application.Finance;

/// <summary>Eigene Angaben zum Finanzplan, je Art ein Dokument. Alles liegt nur verschlüsselt in der Datenbank.</summary>
public interface IFinanceStore
{
    Task<T?> ReadAsync<T>(string kind, CancellationToken cancellationToken) where T : class;

    /// <summary>Liest, ändert und schreibt nacheinander, damit zwei schnelle Klicks sich nicht überschreiben.</summary>
    Task<T> UpdateAsync<T>(string kind, Func<T?, T> change, CancellationToken cancellationToken) where T : class;
}

/// <summary>Was der Nutzer nicht mehr sehen will, mit dem Tag der Entscheidung, und welche Vorschläge er umsetzt.</summary>
public sealed record FinanceDecisions(IReadOnlyDictionary<string, DateOnly> Dismissed, IReadOnlyDictionary<string, AcceptedIdea>? Accepted = null);

public static class FinanceDocuments
{
    public const string CategoryRules = "category-rules";
    public const string Decisions = "decisions";
    public const string Plan = "plan";
    public const string Advice = "advice";
    public const string AiConsent = "ai-consent";
    public const string AiAnswers = "ai-answers";
}
