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

    /// <summary>OG-Coins: die ersten großen Coins nach Bitcoin mit Marktwerten seit 2013 bis 2017, damit Vergleiche mehrere Zyklen umfassen. Neuere wie Solana fehlen deshalb.</summary>
    public static readonly IReadOnlyList<string> Established = ["eth", "xrp", "doge", "ada", "zec", "xmr", "link", "bch", "xlm", "ltc", "etc", "dash"];
    private const int LeastEstablished = 3;

    /// <summary>Große neuere Coins, deren Kurs die App einzeln zeigt; einmal im Jahr mit der Rangliste abgleichen.</summary>
    public static readonly IReadOnlyList<string> Newer = ["bnb", "sol", "trx", "hype", "avax", "sui", "near", "uni", "hbar", "tao_bittensor", "shib", "aave"];

    /// <summary>Verdreifacht sich ein Kurs an einem Tag, ist das bei großen Coins fast immer ein Fehler der Quelle.</summary>
    private const double Glitch = 3;

    /// <summary>
    /// Um wie viel Prozent der gemeinsame Marktwert der <see cref="Established"/> in 90 Tagen stärker stieg als der von Bitcoin. Je Tag zählen nur Coins, die auch am Vortag einen Wert hatten; neue Coins sehen so nicht wie ein Anstieg aus.
    /// </summary>
    /// <param name="from">Erster gewünschter Tag; die 90 Tage davor müssen enthalten sein.</param>
    public static IReadOnlyList<SeriesPoint> Rotation(IEnumerable<AssetDay> rows, DateOnly from)
    {
        var days = rows.GroupBy(r => r.Day).ToDictionary(g => g.Key, g => g.ToDictionary(r => r.Asset, r => r.Cap));
        var level = new Dictionary<DateOnly, double>();
        var result = new List<SeriesPoint>();
        double sum = 0;
        foreach (var day in days.Keys.Order())
        {
            if (!days.TryGetValue(day.AddDays(-1), out var before) || !days[day].TryGetValue("btc", out var bitcoin) || !before.TryGetValue("btc", out var bitcoinBefore)) continue;
            var coins = days[day].Keys.Where(a => a != "btc" && before.ContainsKey(a)).ToArray();
            if (coins.Length < LeastEstablished) continue;
            level[day.AddDays(-1)] = sum;
            level[day] = sum += Math.Log(coins.Sum(a => days[day][a]) / coins.Sum(a => before[a])) - Math.Log(bitcoin / bitcoinBefore);
            if (day >= from && level.TryGetValue(day.AddDays(-Window), out var then)) result.Add(new(day, Math.Round((decimal)((Math.Exp(sum - then) - 1) * 100), 2)));
        }

        return result;
    }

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

        List<SeriesPoint> bitcoin = [], ether = [], pegged = [], season = [], og = [], alts = [];
        var doubtful = new HashSet<string>();
        foreach (var (date, day) in days)
        {
            if (days.TryGetValue(date.AddDays(-1), out var yesterday))
            {
                var moves = new Dictionary<string, (double Cap, double Move)>();
                var jumped = new HashSet<string>();
                foreach (var a in day.Values)
                {
                    if (a.Asset == "btc" || stable.Contains(a.Asset) || a.Price is not > 0 || !yesterday.TryGetValue(a.Asset, out var b) || b.Price is not > 0) continue;
                    var move = a.Price.Value / b.Price.Value;
                    if (move > Glitch) jumped.Add(a.Asset);
                    else if (move > 1 / Glitch || !doubtful.Contains(a.Asset)) moves[a.Asset] = (b.Cap, move - 1);
                }

                doubtful = jumped;
                var old = moves.Where(m => Established.Contains(m.Key)).Select(m => m.Value).ToArray();
                var rest = moves.Where(m => !Established.Contains(m.Key)).Select(m => m.Value).OrderByDescending(m => m.Cap).Take(Top).ToArray();
                if (date >= from && Weighted(old) is { } o) og.Add(new(date, o));
                if (date >= from && Weighted(rest) is { } r) alts.Add(new(date, r));
            }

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
            [MarketIds.OgReturn] = og, [MarketIds.AltReturn] = alts,
        };
    }

    /// <summary>Mittlere Veränderung in Prozent; große Coins zählen stärker.</summary>
    private static decimal? Weighted((double Cap, double Move)[] coins) => coins.Sum(c => c.Cap) is > 0 and var total ? Math.Round((decimal)(coins.Sum(c => c.Cap * c.Move) / total * 100), 5) : null;
}
