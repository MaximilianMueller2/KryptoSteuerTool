using KryptoSteuer.Api.Finance;
using KryptoSteuer.Api.Wealth;
using KryptoSteuer.Application;

namespace KryptoSteuer.Api;

/// <summary>Eine Seite fragt mehrere Auswertungen auf einmal ab, und fast alle brauchen dieselben Zahlungen und dasselbe Vermögen. Hier entsteht beides einmal für alle, die gerade warten.</summary>
public sealed class PageLoads(IServiceScopeFactory scopes)
{
    private readonly SharedRun<FinanceData> _finance = new();
    private readonly SharedRun<WealthService.Loaded> _wealth = new();

    public Task<FinanceData> FinanceAsync(CancellationToken cancellationToken) => _finance.Get(() => RunAsync<FinanceService, FinanceData>(s => s.ReadAsync(CancellationToken.None))).WaitAsync(cancellationToken);

    internal Task<WealthService.Loaded> WealthAsync(CancellationToken cancellationToken) => _wealth.Get(() => RunAsync<WealthService, WealthService.Loaded>(s => s.ReadAsync(CancellationToken.None))).WaitAsync(cancellationToken);

    /// <summary>Nach jedem Speichern, sonst sähe der Nutzer kurz den Stand davor.</summary>
    public void Changed()
    {
        _finance.Changed();
        _wealth.Changed();
    }

    /// <summary>Eigener Datenbankkontext: Bricht die Anfrage ab, die begonnen hat, warten andere womöglich noch.</summary>
    private async Task<T> RunAsync<TService, T>(Func<TService, Task<T>> run) where TService : notnull
    {
        await using var scope = scopes.CreateAsyncScope();
        return await run(scope.ServiceProvider.GetRequiredService<TService>());
    }
}
