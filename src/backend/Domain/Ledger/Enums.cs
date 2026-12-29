namespace KryptoSteuer.Domain.Ledger;

public enum AccountType { Exchange, Wallet, Broker, Bank }

public enum AssetClass { Crypto, Stablecoin, Fiat, Stock, Etf, Etn, Derivative }

public enum TransactionType
{
    Buy, Sell, Trade, Deposit, Withdrawal, TransferIn, TransferOut,
    Staking, Lending, Airdrop, Mining, Bonus, Interest, Dividend,
    Fee, Spend, GiftIn, GiftOut, FuturesPnL, FundingFee, Liquidation,
    /// <summary>Steuer, die der Broker einbehalten (Out) oder erstattet (In) hat, z. B. Abgeltungsteuer bei Trade Republic.</summary>
    Tax,
    /// <summary>Typ der Quelle ist unbekannt; wird nie verworfen, sondern als NeedsReview gespeichert.</summary>
    Unknown,
}

public enum TransactionStatus { Ok, NeedsReview, Ignored }

public enum LegDirection { In, Out }

/// <summary>Steuerliches Regime eines Lots: Altbestand (§ 23 EStG) oder Neubestand (Reform-Entwurf).</summary>
public enum TaxRegime { Alt, Neu }

public enum ImportRunStatus { Pending, Committed }

public enum ReviewItemKind { BalanceMismatch }

public enum ReviewItemStatus { Open, Resolved }
