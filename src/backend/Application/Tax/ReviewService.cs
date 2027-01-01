using System.Globalization;
using System.Text.Json;
using KryptoSteuer.Application.Accounts;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Model;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Application.Tax;

/// <summary>Port: Entscheidungen der Review-Queue und das Audit-Log dazu.</summary>
public interface IReviewStore
{
    Task<IReadOnlyList<ReviewDecision>> GetDecisionsAsync(CancellationToken cancellationToken);
    Task<Transaction?> GetTransactionAsync(Guid id, CancellationToken cancellationToken);
    Task<ReviewDecision?> GetDecisionAsync(Guid transactionId, CancellationToken cancellationToken);
    /// <summary>Speichert die Entscheidung (ersetzt eine vorhandene) zusammen mit dem Audit-Eintrag.</summary>
    Task SaveAsync(ReviewDecision decision, AuditLogEntry audit, CancellationToken cancellationToken);
    Task RemoveAsync(ReviewDecision decision, AuditLogEntry audit, CancellationToken cancellationToken);
    Task<OpeningBalanceDecision?> GetOpeningDecisionAsync(Guid accountId, Guid assetId, DateTimeOffset heldAtUtc, CancellationToken cancellationToken);
    Task SaveAsync(OpeningBalanceDecision decision, AuditLogEntry audit, CancellationToken cancellationToken);
    Task RemoveAsync(OpeningBalanceDecision decision, AuditLogEntry audit, CancellationToken cancellationToken);
}

public sealed record ReviewItemView(
    string Id, FindingKind Kind, string Message, Guid? TransactionId, Guid? AssetId, Guid? AccountId, int? TaxYear, IReadOnlyList<string> Actions,
    string? Symbol, decimal? Quantity, DateTimeOffset? AtUtc, string? Account,
    /// <summary>Nur bei einem Anfangsbestand: Wert zum Kurs des ersten bekannten Tags, als Vorschlag.</summary>
    decimal? EstimateEur = null,
    /// <summary>Nur bei einem zusammengefassten Hinweis: alle Stellen, älteste zuerst.</summary>
    IReadOnlyList<MissingSpan>? Spans = null);

/// <summary>Womit ein Anfangsbestand angesetzt ist.</summary>
public enum OpeningBasis
{
    /// <summary>Ohne Rückfrage zum EZB-Kurs (USD-Stablecoin).</summary>
    Automatic,
    /// <summary>Der Nutzer hat den Kurs des ersten bekannten Tags übernommen.</summary>
    Estimated,
    /// <summary>Kaufdatum oder Kaufpreis stammen vom Nutzer.</summary>
    Stated,
}

/// <summary>Angesetzter Anfangsbestand. <c>PriceSource</c> fehlt, wenn der Betrag angegeben wurde.</summary>
public sealed record OpeningView(
    Guid AccountId, string Account, Guid AssetId, string Symbol, decimal Quantity, DateTimeOffset HeldAtUtc, DateTimeOffset AcquiredAtUtc, decimal CostEur,
    OpeningBasis Basis, string? PriceSource, OpeningOrigin Origin);

public sealed record ReviewList(IReadOnlyList<ReviewItemView> Open, IReadOnlyList<DecisionView> Decisions, IReadOnlyList<OpeningView> Openings);

public sealed record DecisionView(Guid TransactionId, ReviewDecisionKind Kind, Guid? TargetAccountId, string? Note, DateTimeOffset CreatedAtUtc);

public sealed class ReviewException(string message) : Exception(message);

/// <summary>
/// Review-Queue: zeigt die offenen Befunde der Steuer-Engine und speichert Entscheidungen des Nutzers als Overrides mit Audit-Log.
/// Rohdaten und Buchungen bleiben unverändert.
/// </summary>
public sealed class ReviewService(IReviewStore store, TaxRunService taxRuns, IAccountRepository accounts, TimeProvider clock)
{
    public const string ActionOwnTransfer = "transfer-to-own-account";
    public const string ActionAcknowledge = "acknowledge";
    public const string ActionOpening = "opening-balance";
    public const string ActionMissing = "missing-coins";

    private static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Offene Befunde; mit <paramref name="year"/> nur die, die für dieses Steuerjahr zählen (Buchungen bis zum 31.12.).</summary>
    public async Task<ReviewList> ListAsync(CancellationToken cancellationToken, int? year = null)
    {
        var computed = year is { } y
            ? await taxRuns.ComputeAsync(new TaxRunRequest { Year = y }, cancellationToken, throughYearEnd: true)
            : await taxRuns.ComputeAsync(TaxRunRequest.Current(clock), cancellationToken);
        var transactions = computed.Input.Transactions.ToDictionary(t => t.Id);
        var symbols = computed.Input.Assets;
        var names = (await accounts.ListAsync(cancellationToken)).ToDictionary(a => a.Id, a => a.Name);
        // Ein reiner Hinweis ändert nur sein eigenes Jahr; in einem anderen wäre er eine Frage ohne Folge.
        var open = computed.Result.Findings.Where(f => year is null || f.TaxYear == year || !OpenPoints.IsHint(f.Kind)).Select(f =>
        {
            var tx = f.TransactionId is { } id ? transactions.GetValueOrDefault(id) : null;
            // Ohne Angabe der Engine: der erste Coin der Buchung, der keine Gebühr ist.
            var leg = tx?.Legs.FirstOrDefault(l => !l.IsFee && (f.AssetId is null || l.AssetId == f.AssetId));
            var asset = f.AssetId ?? leg?.AssetId;
            var account = f.AccountId ?? tx?.AccountId;
            return new ReviewItemView(OpenPoints.IsHint(f.Kind) ? $"{f.Kind}:{f.AssetId}:{f.AccountId}:{f.TaxYear}" : $"{f.Kind}:{f.TransactionId?.ToString() ?? f.AssetId?.ToString() ?? "-"}", f.Kind, f.Message,
                f.TransactionId, f.AssetId, f.AccountId, f.TaxYear, ActionsFor(f.Kind),
                asset is { } a ? symbols.GetValueOrDefault(a)?.Symbol : null, f.Quantity ?? leg?.Amount, f.AtUtc ?? tx?.TimestampUtc,
                account is { } n ? names.GetValueOrDefault(n) : null,
                f is { Kind: FindingKind.UnknownAcquisition or FindingKind.UnknownInflow, AssetId: { } o, AtUtc: { } at } ? computed.Input.Prices.Find(o, at)?.EurPrice * f.Quantity : null, f.Spans);
        }).ToList();
        var decisions = (await store.GetDecisionsAsync(cancellationToken))
            .Select(d => new DecisionView(d.TransactionId, d.Kind, d.TargetAccountId, d.Note, d.CreatedAtUtc)).ToList();
        var openings = Openings(computed.Result, symbols, names);
        return new ReviewList(open, decisions, openings);
    }

    public static IReadOnlyList<OpeningView> Openings(TaxEngineResult result, IReadOnlyDictionary<Guid, Asset> assets, IReadOnlyDictionary<Guid, string> names) =>
        result.Openings.Where(o => o.Quantity > 0).Select(o => new OpeningView(o.AccountId, names.GetValueOrDefault(o.AccountId, "?"), o.AssetId, assets[o.AssetId].Symbol, o.Quantity,
                o.HeldAtUtc, o.AcquiredAtUtc, o.CostEur,
                !o.Purchase.IsEstimate ? OpeningBasis.Stated : OpeningBalances.IsAutomatic(assets[o.AssetId]) ? OpeningBasis.Automatic : OpeningBasis.Estimated,
                o.PriceSource, o.Origin))
            .OrderBy(o => o.Account, StringComparer.Ordinal).ThenBy(o => o.Symbol, StringComparer.Ordinal).ThenBy(o => o.HeldAtUtc).ToList();

    private static IReadOnlyList<string> ActionsFor(FindingKind kind) => kind switch
    {
        FindingKind.UnmatchedTransferOut => [ActionOwnTransfer],
        FindingKind.TransactionNeedsReview => [ActionAcknowledge],
        FindingKind.UnknownAcquisition or FindingKind.UnknownInflow => [ActionOpening],
        FindingKind.NegativeHolding => [ActionMissing],
        _ => [],
    };

    /// <summary>Auszahlung gilt als Transfer auf ein eigenes Konto; ohne <paramref name="targetAccountId"/> wird ein Konto vom Typ Wallet angelegt.</summary>
    public async Task<DecisionView> DecideOwnTransferAsync(
        Guid transactionId, Guid? targetAccountId, string? newAccountName, string? note, CancellationToken cancellationToken)
    {
        var tx = await store.GetTransactionAsync(transactionId, cancellationToken) ?? throw new ReviewException("Buchung nicht gefunden.");
        if (tx.Type is not (TransactionType.TransferOut or TransactionType.Withdrawal))
            throw new ReviewException("Nur Auszahlungen können als Transfer auf ein eigenes Konto markiert werden.");

        Guid target;
        if (targetAccountId is { } id)
        {
            if ((await accounts.ListAsync(cancellationToken)).All(a => a.Id != id)) throw new ReviewException("Zielkonto nicht gefunden.");
            target = id;
        }
        else if (!string.IsNullOrWhiteSpace(newAccountName))
        {
            var account = new Account { Name = newAccountName.Trim(), Type = AccountType.Wallet, Platform = "Wallet" };
            await accounts.AddAsync(account, cancellationToken);
            target = account.Id;
        }
        else throw new ReviewException("Zielkonto oder Name für ein neues Konto angeben.");

        if (target == tx.AccountId) throw new ReviewException("Das Zielkonto muss ein anderes Konto als das Quellkonto sein.");
        return await SaveAsync(tx, ReviewDecisionKind.TransferToOwnAccount, target, note, cancellationToken);
    }

    public async Task<DecisionView> AcknowledgeAsync(Guid transactionId, string? note, CancellationToken cancellationToken)
    {
        var tx = await store.GetTransactionAsync(transactionId, cancellationToken) ?? throw new ReviewException("Buchung nicht gefunden.");
        if (tx.Status != TransactionStatus.NeedsReview) throw new ReviewException("Nur Buchungen zur Prüfung können bestätigt werden.");
        return await SaveAsync(tx, ReviewDecisionKind.Acknowledged, null, note, cancellationToken);
    }

    public async Task<bool> RevokeAsync(Guid transactionId, string? reason, CancellationToken cancellationToken)
    {
        var existing = await store.GetDecisionAsync(transactionId, cancellationToken);
        if (existing is null) return false;
        await store.RemoveAsync(existing, Audit(existing.Id, existing, null, reason ?? "Entscheidung zurückgenommen"), cancellationToken);
        return true;
    }

    /// <summary>
    /// Kauf von Coins ohne Kauf in den Daten festlegen; <paramref name="heldAtUtc"/> sagt, welcher Bestand gemeint ist (fehlt es, der erste). Ohne
    /// <paramref name="acquiredOn"/> und <paramref name="costEur"/> gilt der Kurs des ersten bekannten Tags, nur mit Datum der Kurs dieses Tages.
    /// Fehlen die Coins ohne jeden Hinweis in den Daten, ist eine Angabe nötig; nur dort sind auch 0 EUR erlaubt, als bewusste, vorsichtige Wahl.
    /// </summary>
    public async Task DecideOpeningAsync(
        Guid accountId, Guid assetId, DateTimeOffset? heldAtUtc, DateOnly? acquiredOn, decimal? costEur, string? note, CancellationToken cancellationToken)
    {
        var data = await taxRuns.DataAsync(cancellationToken);
        var opening = data.Openings.Where(o => o.AccountId == accountId && o.AssetId == assetId && o.Origin is not (OpeningOrigin.Unexplained or OpeningOrigin.FuturesLost))
            .OrderBy(o => o.HeldAtUtc).FirstOrDefault(o => heldAtUtc is null || o.HeldAtUtc == heldAtUtc);
        if (opening is null)
        {
            var findings = (await taxRuns.ComputeAsync(TaxRunRequest.Current(clock), cancellationToken)).Result.Findings;
            var missing = findings.FirstOrDefault(f => f.Kind == FindingKind.NegativeHolding && f.AccountId == accountId && f.AssetId == assetId && f.AtUtc == heldAtUtc)
                ?? throw new ReviewException("Für diesen Coin fehlt zu diesem Zeitpunkt kein Kauf.");
            if (acquiredOn is null && costEur is null) throw new ReviewException("Gib ein Kaufdatum oder einen Kaufpreis an.");
            opening = new OpeningBalance(accountId, assetId, missing.Quantity!.Value, missing.AtUtc!.Value, null, OpeningOrigin.Unexplained);
        }

        var unexplained = opening.Origin == OpeningOrigin.Unexplained;
        if (costEur < 0 || (costEur == 0 && !unexplained)) throw new ReviewException("Der Kaufpreis muss größer als 0 sein.");
        if (acquiredOn > BerlinTime.DateOf(opening.HeldAtUtc))
            throw new ReviewException($"Am {BerlinTime.DateOf(opening.HeldAtUtc).ToString("dd.MM.yyyy", De)} waren die Coins schon da. Das Kaufdatum muss davor liegen.");
        if (acquiredOn < new DateOnly(2009, 1, 3)) throw new ReviewException("Das Kaufdatum liegt vor der Entstehung von Bitcoin.");

        var symbol = data.AssetsById[assetId].Symbol;
        var before = await store.GetOpeningDecisionAsync(accountId, assetId, opening.HeldAtUtc, cancellationToken);
        var decision = new OpeningBalanceDecision
        {
            Id = before?.Id ?? Guid.NewGuid(), AccountId = accountId, AssetId = assetId, Quantity = opening.Quantity, HeldAtUtc = opening.HeldAtUtc,
            AcquiredOn = acquiredOn, CostEur = costEur, Unexplained = unexplained, Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(), CreatedAtUtc = clock.GetUtcNow(),
        };
        var basis = (acquiredOn, costEur) switch
        {
            (null, null) => "Kauf unbekannt, angesetzt mit dem Kurs vom " + BerlinTime.DateOf(opening.HeldAtUtc).ToString("dd.MM.yyyy", De),
            ({ } d, null) => $"gekauft am {d.ToString("dd.MM.yyyy", De)} (eigene Angabe), Kurs dieses Tages",
            (null, { } c) => $"bezahlt {c.ToString("N2", De)} EUR (eigene Angabe), Kaufdatum unbekannt",
            ({ } d, { } c) => $"gekauft am {d.ToString("dd.MM.yyyy", De)} für {c.ToString("N2", De)} EUR (eigene Angabe)",
        };
        await store.SaveAsync(decision, Audit(decision.Id, before, decision,
            $"{(opening.Origin == OpeningOrigin.BeforeExport ? "Anfangsbestand" : "Zugang ohne Beleg")} {opening.Quantity.ToString("0.########", De)} {symbol}: {basis}" + (decision.Note is null ? "" : $". {decision.Note}"),
            nameof(OpeningBalanceDecision)), cancellationToken);
    }

    public async Task<bool> RevokeOpeningAsync(Guid accountId, Guid assetId, DateTimeOffset? heldAtUtc, CancellationToken cancellationToken)
    {
        heldAtUtc ??= (await taxRuns.DataAsync(cancellationToken)).Openings.Where(o => o.AccountId == accountId && o.AssetId == assetId).Min(o => (DateTimeOffset?)o.HeldAtUtc);
        if (heldAtUtc is not { } held || await store.GetOpeningDecisionAsync(accountId, assetId, held, cancellationToken) is not { } existing) return false;
        await store.RemoveAsync(existing, Audit(existing.Id, existing, null, "Angabe zu Coins ohne Kaufbeleg zurückgenommen", nameof(OpeningBalanceDecision)), cancellationToken);
        return true;
    }

    private async Task<DecisionView> SaveAsync(Transaction tx, ReviewDecisionKind kind, Guid? target, string? note, CancellationToken cancellationToken)
    {
        var before = await store.GetDecisionAsync(tx.Id, cancellationToken);
        var decision = new ReviewDecision
        {
            Id = before?.Id ?? Guid.NewGuid(), Kind = kind, TransactionId = tx.Id, TargetAccountId = target,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(), CreatedAtUtc = clock.GetUtcNow(),
        };
        await store.SaveAsync(decision, Audit(decision.Id, before, decision, note ?? $"Entscheidung {kind}"), cancellationToken);
        return new DecisionView(decision.TransactionId, decision.Kind, decision.TargetAccountId, decision.Note, decision.CreatedAtUtc);
    }

    private AuditLogEntry Audit<T>(Guid entityId, T? before, T? after, string reason, string entityType = nameof(ReviewDecision)) where T : class => new()
    {
        TimestampUtc = clock.GetUtcNow(), EntityType = entityType, EntityId = entityId,
        BeforeJson = before is null ? null : JsonSerializer.Serialize(before, Json),
        AfterJson = after is null ? null : JsonSerializer.Serialize(after, Json),
        Reason = reason,
    };
}
