using KryptoSteuer.Api.Market;
using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Api.Wealth;

/// <summary>
/// Kurse eingetragener Edelmetalle je Gramm in Euro, aus den laufenden Kursen der Rohstoffe (<see cref="AssetLivePrices"/>). Gefragt wird nur, wenn der Nutzer Edelmetall nach Gewicht besitzt; übertragen wird nichts davon.
/// Der letzte Kurs jedes Tages bleibt gespeichert und gilt, solange die Quelle gestört ist.
/// </summary>
public sealed class MetalPrices(AssetLivePrices live, IMarketSeriesStore series, TimeProvider clock)
{
    private const string Prefix = "metal:";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(1);
    /// <summary>Ältere Kurse zeigt die Seite noch, für den Tagesstand sind sie zu alt.</summary>
    public const int MaxAgeDays = 3;

    public async Task<IReadOnlyDictionary<Metal, MetalPrice>> GetAsync(IReadOnlyCollection<Metal> metals, CancellationToken cancellationToken)
    {
        var prices = new Dictionary<Metal, MetalPrice>();
        if (metals.Count == 0) return prices;
        var today = BerlinTime.DateOf(clock.GetUtcNow());
        var now = (await live.GetAsync(cancellationToken, Patience)).Assets;
        foreach (var metal in metals.Distinct())
        {
            var id = metal.ToString().ToLowerInvariant();
            if (now.FirstOrDefault(a => a.Id == id) is { Price: > 0 and var ounce, Unit: AssetCatalog.Ounce })
            {
                var gram = Math.Round(ounce / Possession.GramsPerOunce, 6);
                await series.SaveAsync(Prefix + id, [new(today, gram)], cancellationToken);
                prices[metal] = new(gram, today);
            }
            else if ((await series.LoadAsync(Prefix + id, cancellationToken)).LastOrDefault() is { Value: > 0 } last) prices[metal] = new(last.Value, last.Day);
        }

        return prices;
    }
}
