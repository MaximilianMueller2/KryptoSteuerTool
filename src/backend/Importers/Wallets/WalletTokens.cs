namespace KryptoSteuer.Importers.Wallets;

/// <param name="Address">Vertragsadresse (Ethereum) oder Mint (Solana).</param>
public sealed record WalletToken(string Symbol, string Address, int Decimals);

/// <summary>
/// Verbreitete Token mit ihrer Vertragsadresse. Kürzel und Nachkommastellen sind am 29.12.2026 abgeglichen: bei Ethereum mit den Verträgen selbst, bei Solana mit CoinGecko. Neue Token nur nach demselben Abgleich eintragen, nie nach dem Namen allein.
/// </summary>
public static class WalletTokens
{
    public static readonly IReadOnlyList<WalletToken> Ethereum =
    [
        new("USDC", "0xA0b86991c6218b36c1d19D4a2e9Eb0cE3606eB48", 6), new("USDT", "0xdAC17F958D2ee523a2206206994597C13D831ec7", 6),
        new("DAI", "0x6B175474E89094C44Da98b954EedeAC495271d0F", 18), new("EURC", "0x1aBaEA1f7C830bD89Acc67eC4af516284b1bC33c", 6),
        new("WBTC", "0x2260FAC5E5542a773Aa44fBCfeDf7C193bc2C599", 8), new("WETH", "0xC02aaA39b223FE8D0A0e5C4F27eAD9083C756Cc2", 18),
        new("STETH", "0xae7ab96520DE3A18E5e111B5EaAb095312D7fE84", 18), new("WSTETH", "0x7f39C581F595B53c5cb19bD0b3f8dA6c935E2Ca0", 18),
        new("RETH", "0xae78736Cd615f374D3085123A210448E74Fc6393", 18), new("LINK", "0x514910771AF9Ca656af840dff83E8264EcF986CA", 18),
        new("UNI", "0x1f9840a85d5aF5bf1D1762F925BDADdC4201F984", 18), new("AAVE", "0x7Fc66500c84A76Ad7e9c93437bFc5Ac33E2DDaE9", 18),
        new("SHIB", "0x95aD61b0a150d79219dCF64E1E6Cc01f0B64C4cE", 18), new("PEPE", "0x6982508145454Ce325dDbE47a25d4ec3d2311933", 18),
        new("ONDO", "0xfAbA6f8e4a5E8Ab82F62fe7C39859FA577269BE3", 18), new("ENA", "0x57e114B691Db790C35207b2e685D4A43181e6061", 18),
        new("RENDER", "0x6De037ef9aD2725EB40118Bb1702EBb27e4Aeb24", 18), new("POL", "0x455e53CBB86018Ac2B8092FdCd39d8444aFFC3F6", 18),
    ];

    public static readonly IReadOnlyList<WalletToken> Solana =
    [
        new("USDC", "EPjFWdd5AufqSSqeM2qN1xzybapC8G4wEGGkZwyTDt1v", 6), new("USDT", "Es9vMFrzaCERmJfrF4H2FYD4KCoNkY11McCe8BenwNYB", 6),
        new("EURC", "HzwqbKZw8HxMN6bF2yFZNrht3c2iXXzpKcFu7uBEDKtr", 6), new("JUP", "JUPyiwrYJFskUPiHa7hkeR8VUtAeFoSYbKedZNsDvCN", 6),
        new("BONK", "DezXAZ8z7PnrnRJjz3wXBoRgixCa6xjnB7YaB1pPB263", 5), new("WIF", "EKpQGSJtjMFqKZ9KQanSqYXRcF8fBopzLHYxdM65zcjm", 6),
        new("JITOSOL", "J1toso1uCk3RLmjorhTtrVwY9HJ7X8V9yYac6Y7kGCPn", 9), new("MSOL", "mSoLzYCxHdYgdzU16g5QSh3i5K3z3KZK7ytfqcJm7So", 9),
        new("RENDER", "rndrizKT3MK1iimdxRdWabcF7Zg7AR5T4nud4EkHBof", 8), new("PYTH", "HZ1JovNiVvGrGNiiYvEozEVgZ58xaU3RKwX8eACQBCt3", 6),
        new("RAY", "4k3Dyjzvzp8eMZWUXbBCjEvwSkkk59S5iCNLY3QrkX6R", 6),
    ];

    /// <summary>Beide Token-Programme von Solana, das ursprüngliche und „Token-2022“.</summary>
    public static readonly string[] SolanaPrograms = ["TokenkegQfeZyiNwAJbNbGKPFXCWuBvf9Ss623VQ5DA", "TokenzQdBNbLqP5VEhdkAS6EPFLC1PHnBqCXEpPxuEb"];
    public const string SolanaStake = "Stake11111111111111111111111111111111111111";
}
