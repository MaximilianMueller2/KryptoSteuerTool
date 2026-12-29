using KryptoSteuer.Application.Accounts;
using KryptoSteuer.Application.Banking;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Finance;
using KryptoSteuer.Application.Tax;
using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Banking;
using KryptoSteuer.Importers.TradeRepublic;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Api.Finance;

/// <summary>Lädt, woraus Geldfluss und Finanzplan entstehen: Buchungen, Bankumsätze und Kartenzahlungen.</summary>
public sealed class PaymentSource(TaxRunService tax, ITaxDataStore data, IAccountRepository accounts, IBankMoveStore moves, TimeProvider clock)
{
    public async Task<(CashFlowInput Input, IReadOnlyList<Account> Accounts)> LoadAsync(CancellationToken cancellationToken)
    {
        var taxData = await tax.DataAsync(cancellationToken);
        var list = await accounts.ListAsync(cancellationToken);
        var cards = list.Any(a => string.Equals(a.Platform, "TradeRepublic", StringComparison.OrdinalIgnoreCase))
            ? (await data.GetRawRecordsAsync(TradeRepublicCsvImporter.SourceName, "", cancellationToken)).Select(r => TradeRepublicCsvImporter.CardPaymentOf(r.AccountId, r.Record)).OfType<CardPayment>().ToList() : [];
        return (new CashFlowInput(taxData.Transactions, taxData.AssetsById, BerlinTime.DateOf(clock.GetUtcNow()))
        {
            Banks = list.Where(a => a.Type == AccountType.Bank).Select(a => a.Id).ToHashSet(), Moves = await moves.ListAsync(null, DateOnly.MinValue, int.MaxValue, cancellationToken), Cards = cards,
            OwnIbans = [.. list.Where(a => a.Type != AccountType.Wallet).Select(a => a.Identifier).OfType<string>()],
        }, list);
    }
}

/// <summary>Finanzplan: Zahlungen des Alltags mit Kategorie. Nur Anzeige, geht nie in Steuer, Report oder KI ein.</summary>
public sealed class FinanceService(PaymentSource source, IFinanceStore store, IExchangeSyncStore connections, TimeProvider clock)
{
    public async Task<SpendingView?> SpendingAsync(CancellationToken cancellationToken)
    {
        var (input, _) = await source.LoadAsync(cancellationToken);
        var payments = Payments.From(input);
        if (payments.Count == 0) return null;
        var rules = await store.ReadAsync<CategoryRules>(FinanceDocuments.CategoryRules, cancellationToken) ?? CategoryRules.Empty;
        var bank = input.Moves.Where(m => input.Banks.Contains(m.Move.AccountId)).ToList();
        var dismissed = (await store.ReadAsync<FinanceDecisions>(FinanceDocuments.Decisions, cancellationToken))?.Dismissed.Keys;
        var view = Spending.Build(payments, rules, await KnownUntilAsync(input, payments, cancellationToken), bank.Count > 0 ? bank.Min(m => m.Move.Day) : null, bank.Count(m => m.Move.Currency != "EUR"), input.Today);
        return dismissed is null || view is null ? view : view with { Dismissed = [.. dismissed] };
    }

    /// <summary>Die Quelle, die am weitesten zurückliegt, bestimmt, bis wann nichts fehlt. Eine Bank ist bis zum letzten Abruf vollständig, auch ohne neue Umsätze.</summary>
    private async Task<DateOnly> KnownUntilAsync(CashFlowInput input, IReadOnlyList<Payment> payments, CancellationToken cancellationToken)
    {
        var until = input.Today;
        foreach (var account in payments.GroupBy(p => p.AccountId))
        {
            var last = account.Max(p => p.Day);
            if (input.Transactions.Where(t => t.AccountId == account.Key).Select(t => BerlinTime.DateOf(t.TimestampUtc)).DefaultIfEmpty().Max() is var booked && booked > last) last = booked;
            if (input.Banks.Contains(account.Key) && (await connections.GetCredentialAsync(account.Key, BankSyncService.ProviderKey, cancellationToken))?.LastSyncAtUtc is { } sync && BerlinTime.DateOf(sync) > last) last = BerlinTime.DateOf(sync);
            if (last < until) until = last;
        }
        return until;
    }

    /// <summary>Blendet einen Hinweis dauerhaft aus oder zeigt ihn wieder.</summary>
    public Task DismissAsync(string id, bool dismissed, CancellationToken cancellationToken) => store.UpdateAsync<FinanceDecisions>(FinanceDocuments.Decisions, before =>
    {
        var all = new Dictionary<string, DateOnly>(before?.Dismissed ?? new Dictionary<string, DateOnly>());
        if (!dismissed) all.Remove(id);
        else all.TryAdd(id, BerlinTime.DateOf(clock.GetUtcNow()));
        return new(all);
    }, cancellationToken);

    /// <summary>Ordnet eine Zahlung zu, mit <paramref name="all"/> alle desselben Händlers. Ohne Kategorie gilt wieder, was die App erkennt. <c>false</c>, wenn es die Zahlung nicht gibt.</summary>
    public async Task<bool> AssignAsync(string paymentId, PaymentCategory? category, bool all, CancellationToken cancellationToken)
    {
        var payment = Payments.From((await source.LoadAsync(cancellationToken)).Input).FirstOrDefault(p => p.Id == paymentId);
        if (payment is null) return false;
        // Ohne Namen lässt sich keine Regel bilden; dann gilt die Zuordnung nur hier.
        var merchant = all || category is null ? Merchants.KeyOf(payment) : null;
        await store.UpdateAsync<CategoryRules>(FinanceDocuments.CategoryRules, before =>
        {
            var (merchants, payments) = (new Dictionary<string, PaymentCategory>(before?.Merchants ?? CategoryRules.Empty.Merchants), new Dictionary<string, PaymentCategory>(before?.Payments ?? CategoryRules.Empty.Payments));
            payments.Remove(paymentId);
            if (category is null) { if (merchant is not null) merchants.Remove(merchant); }
            else if (merchant is not null) merchants[merchant] = category.Value;
            else payments[paymentId] = category.Value;
            return new(merchants, payments);
        }, cancellationToken);
        return true;
    }
}
