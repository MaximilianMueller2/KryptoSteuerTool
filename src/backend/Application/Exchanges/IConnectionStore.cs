using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Application.Exchanges;

/// <summary>Port: letzter bestätigter Stand je Konto und Protokoll der Abrufe.</summary>
public interface IConnectionStore
{
    Task<StoredStanding?> StandingAsync(Guid accountId, string provider, CancellationToken cancellationToken);
    Task SaveStandingAsync(Guid accountId, string provider, StoredStanding standing, CancellationToken cancellationToken);
    Task DeleteStandingAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>Hängt einen Abruf an oder zählt den letzten weiter, wenn er gleich endete (<see cref="SyncRun.SameOutcome"/>). Je Konto bleiben nur die jüngsten Zeilen.</summary>
    Task AddRunAsync(SyncRun run, CancellationToken cancellationToken);
    /// <summary>Jüngste Abrufe eines Kontos, neueste zuerst.</summary>
    Task<IReadOnlyList<SyncRun>> RunsAsync(Guid accountId, int count, CancellationToken cancellationToken);
}

/// <param name="AtUtc">Wann der Anbieter diesen Stand genannt hat.</param>
public sealed record StoredStanding(DateTimeOffset AtUtc, ExchangeStanding Standing);
