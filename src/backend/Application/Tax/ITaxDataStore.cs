using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Application.Tax;

/// <summary>Port: liest die Eingabedaten der Steuer-Engine und speichert Berechnungsläufe.</summary>
public interface ITaxDataStore
{
    /// <summary>Stand der Eingabedaten: ändert sich bei jeder Änderung an Buchungen, Assets, Kursen oder Entscheidungen.</summary>
    Task<Guid> GetStampAsync(CancellationToken cancellationToken);

    /// <summary>Alle Buchungen mit Beinen (auch Ignored und NeedsReview; die Engine entscheidet).</summary>
    Task<IReadOnlyList<Transaction>> GetTransactionsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<Asset>> GetAssetsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<Price>> GetPricesAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<ReviewDecision>> GetDecisionsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<OpeningBalanceDecision>> GetOpeningDecisionsAsync(CancellationToken cancellationToken);

    /// <summary>Rohzeilen einer Quelle, deren externe ID mit <paramref name="externalIdPrefix"/> beginnt, mit ihrem Konto.</summary>
    Task<IReadOnlyList<AccountRawRecord>> GetRawRecordsAsync(string source, string externalIdPrefix, CancellationToken cancellationToken);

    Task AddRunAsync(TaxRun run, CancellationToken cancellationToken);

    Task<TaxRun?> GetLatestRunAsync(int year, CancellationToken cancellationToken);

    Task<TaxRun?> GetRunAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Gespeicherte Krypto-Reports, neueste zuerst.</summary>
    Task<IReadOnlyList<TaxRun>> ListFilingsAsync(CancellationToken cancellationToken);

    /// <summary>Löscht einen Krypto-Report (nur Läufe mit <see cref="TaxRun.IsFiling"/>) und schreibt den Audit-Eintrag.</summary>
    Task<bool> DeleteFilingAsync(Guid id, AuditLogEntry audit, CancellationToken cancellationToken);
}
