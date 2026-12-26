using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Application.Market;

/// <param name="Cap">Marktwert in USD.</param>
public sealed record AssetDay(string Asset, DateOnly Day, double Cap, double? Price);

/// <summary>Bitcoin-Dominanz und Altcoin-Season-Index aus Marktwerten und Kursen einzelner Coins.</summary>
public static class AltcoinMarket
{
    public const int Window = 90;
    private const int Top = 50;
    private const int MinCoins = 30;

    /// <summary>Coins, deren Marktwert anteilig in den Gesamtmarkt eingeht. Auch früher große, heute wertlose Coins stehen hier, sonst sähe die Vergangenheit zu gut aus.</summary>
    public static readonly IReadOnlyList<string> Coins =
        ("btc eth bnb xrp sol trx hype zec doge xmr link ada xlm bch cc ltc near uni avax strx sui gram hbar tao_bittensor shib ena cro vvv aave morpho aster sky_sky mkr wld algo dot icp etc arb kas mnt "
        + "render rndr xdc jup atom vet fil apt op pol matic inj imx stx grt theta ftm s eos neo xtz dash xem miota luna waves egld sand mana axs gala flow chz zil bat comp snx crv yfi sushi 1inch ens ldo rune "
        + "kava ksm celo okb leo gt kcs ht ftt bsv btg dcr qtum ont icx lsk zrx omg rvn dgb nano sc holo hnt ar pepe wif bonk floki pengu trump fet ondo sei tia pyth jto w dydx gmx blur cfx core qnt nexo bera ip "
        + "kaia klay fartcoin virtual spx pump zro ethfi pendle mina rose zen ankr skl storj audio glm lrc enj ocean bttc jst sun twt cake flr iotx kda astr xec axl akt").Split(' ');

    /// <summary>An den Dollar oder andere Werte gebundene Coins: zählen zum Gesamtmarkt, sind aber keine Altcoins.</summary>
    public static readonly IReadOnlyList<string> Stable = ["usdt", "usdc", "dai", "usds", "usde", "usd1", "usdg", "rlusd", "pyusd", "tusd", "busd", "usdd", "fdusd", "gusd", "pax", "husd", "ust", "frax", "xaut", "paxg"];

    /// <param name="from">Erster gewünschter Tag; für den Vergleich müssen die 90 Tage davor enthalten sein.</param>
    public static IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> Calculate(IEnumerable<AssetDay> rows, DateOnly from)
    {
        var stable = Stable.ToHashSet();
        var days = new SortedDictionary<DateOnly, Dictionary<string, AssetDay>>();
        foreach (var row in rows)
        {
            if (!days.TryGetValue(row.Day, out var day)) days[row.Day] = day = [];
            day[row.Asset] = row;
        }

        List<SeriesPoint> bitcoin = [], ether = [], pegged = [], season = [];
        foreach (var (date, day) in days)
        {
            if (date < from || !day.TryGetValue("btc", out var btc)) continue;
            var total = day.Values.Sum(a => a.Cap);
            void Add(List<SeriesPoint> list, double cap) => list.Add(new(date, Math.Round((decimal)(cap / total * 100), 3)));
            Add(bitcoin, btc.Cap);
            Add(ether, day.TryGetValue("eth", out var eth) ? eth.Cap : 0);
            Add(pegged, day.Values.Where(a => stable.Contains(a.Asset)).Sum(a => a.Cap));

            if (btc.Price is not { } btcNow || !days.TryGetValue(date.AddDays(-Window), out var before) || !before.TryGetValue("btc", out var btcThen) || btcThen.Price is not { } btcBefore) continue;
            var better = day.Values.Where(a => a.Asset != "btc" && a.Price is > 0 && !stable.Contains(a.Asset)).OrderByDescending(a => a.Cap).Take(Top)
                .Where(a => before.TryGetValue(a.Asset, out var b) && b.Price is > 0)
                .Select(a => a.Price / before[a.Asset].Price > btcNow / btcBefore).ToArray();
            if (better.Length >= MinCoins) season.Add(new(date, Math.Round((decimal)better.Count(x => x) / better.Length * 100, 1)));
        }

        return new Dictionary<string, IReadOnlyList<SeriesPoint>>
        {
            [MarketIds.DominanceBitcoin] = bitcoin, [MarketIds.DominanceEther] = ether, [MarketIds.DominanceStable] = pegged, [MarketIds.AltcoinSeason] = season,
        };
    }
}
