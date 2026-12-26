using System.Text.RegularExpressions;

namespace KryptoSteuer.Application.Wealth;

/// <summary>
/// Erkennt börsengehandelte Produkte, die genau einen Coin abbilden (z. B. „CoinShares Physical XRP“). Ihr Kurs folgt dem Coin, deshalb lässt sich ein alter
/// Handelskurs fortschreiben. Körbe, Hebelprodukte und Aktien von Krypto-Unternehmen gehören nicht dazu.
/// </summary>
public static partial class CoinProducts
{
    private static readonly (string Name, string Symbol)[] Coins =
    [
        ("Bitcoin Cash", "BCH"), ("Bitcoin", "BTC"), ("BTC", "BTC"), ("Ethereum", "ETH"), ("Ether", "ETH"), ("ETH", "ETH"), ("XRP", "XRP"), ("Ripple", "XRP"), ("Solana", "SOL"), ("SOL", "SOL"),
        ("Cardano", "ADA"), ("Polkadot", "DOT"), ("Litecoin", "LTC"), ("Chainlink", "LINK"), ("Avalanche", "AVAX"), ("Algorand", "ALGO"), ("Tezos", "XTZ"), ("Cosmos", "ATOM"),
        ("Stellar", "XLM"), ("Uniswap", "UNI"), ("Dogecoin", "DOGE"), ("Hedera", "HBAR"), ("Aave", "AAVE"), ("Injective", "INJ"), ("Sui", "SUI"),
    ];

    /// <summary>Anbieter und Wörter, die ein solches Produkt ausmachen. Der Coin allein genügt nicht: „Bitcoin Group SE“ ist eine Aktie.</summary>
    [GeneratedRegex(@"\b(physical(ly)?|etp|etn|etc|21shares|coinshares|wisdomtree|vaneck|bitwise|btcetc|ishares|valour|virtune|invesco|fidelity)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Product();

    [GeneratedRegex(@"\b(short|long|leveraged?|inverse|[2-9]x|x[2-9]|basket|index|top ?\d+|companies|miners?|mining|equity|equities|innovators|blockchain|covered|yield|income|mix|multi|altcoins?|mega ?cap)\b|&|\+",
        RegexOptions.IgnoreCase)]
    private static partial Regex Mixed();

    /// <summary>Kürzel des abgebildeten Coins oder <c>null</c>.</summary>
    public static string? CoinOf(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || !Product().IsMatch(name) || Mixed().IsMatch(name)) return null;
        var found = new HashSet<string>();
        var rest = name;
        foreach (var (word, symbol) in Coins)
        {
            var next = Regex.Replace(rest, $@"\b{word}\b", " ", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (next != rest) found.Add(symbol);
            rest = next;
        }

        return found.Count == 1 ? found.Single() : null;
    }
}
