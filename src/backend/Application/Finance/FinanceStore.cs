namespace KryptoSteuer.Application.Finance;

/// <summary>Eigene Angaben zum Finanzplan, je Art ein Dokument. Alles liegt nur verschlüsselt in der Datenbank.</summary>
public interface IFinanceStore
{
    Task<T?> ReadAsync<T>(string kind, CancellationToken cancellationToken) where T : class;

    /// <summary>Liest, ändert und schreibt nacheinander, damit zwei schnelle Klicks sich nicht überschreiben.</summary>
    Task<T> UpdateAsync<T>(string kind, Func<T?, T> change, CancellationToken cancellationToken) where T : class;
}

public static class FinanceDocuments
{
    public const string CategoryRules = "category-rules";
}
