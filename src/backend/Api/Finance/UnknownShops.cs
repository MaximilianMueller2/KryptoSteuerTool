using KryptoSteuer.Application.Finance;

namespace KryptoSteuer.Api.Finance;

/// <summary>Unbekannte Läden aus den eigenen Zahlungen. Was davon eine KI sehen darf, entscheidet allein <see cref="ShopSorting"/>.</summary>
public sealed class UnknownShops(FinanceService finance, IFinanceStore store, PageLoads loads) : IUnknownShops
{
    public async Task<IReadOnlyList<Shop>> LoadAsync(CancellationToken cancellationToken)
    {
        if (await finance.SpendingAsync(cancellationToken) is not { } spending) return [];
        return ShopSorting.Unknown(spending.Known, await store.ReadAsync<CategoryRules>(FinanceDocuments.CategoryRules, cancellationToken) ?? CategoryRules.Empty);
    }

    public async Task SaveAsync(IReadOnlyDictionary<string, PaymentCategory> sorted, CancellationToken cancellationToken)
    {
        await store.UpdateAsync<CategoryRules>(FinanceDocuments.CategoryRules, before =>
        {
            var all = new Dictionary<string, PaymentCategory>((before ?? CategoryRules.Empty).Sorted ?? new Dictionary<string, PaymentCategory>());
            foreach (var (shop, category) in sorted) all[shop] = category;
            return (before ?? CategoryRules.Empty) with { Sorted = all };
        }, cancellationToken);
        // Läuft im Hintergrund, also außerhalb der Anfragen, nach denen die App das von selbst tut.
        loads.Changed();
    }
}
