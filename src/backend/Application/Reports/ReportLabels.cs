using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Model;

namespace KryptoSteuer.Application.Reports;

/// <summary>Deutsche Bezeichnungen für Berichte (statt interner Namen), damit das Finanzamt sie ohne Erklärung versteht.</summary>
public static class ReportLabels
{
    public static string Treatment(TaxTreatment t) => t switch
    {
        TaxTreatment.Section23Taxable => "§ 23 EStG, innerhalb der Haltefrist",
        TaxTreatment.TaxFreeAfterHoldingPeriod => "steuerfrei, Haltefrist über 1 Jahr",
        TaxTreatment.ReformCapital => "Kapitalvermögen (Reform-Regelsatz)",
        TaxTreatment.NetworkFeeNeutral => "Netzwerkgebühr, neutral",
        _ => t.ToString(),
    };

    public static string Income(IncomeKind k) => k switch
    {
        IncomeKind.Staking => "Staking",
        IncomeKind.Lending => "Lending",
        IncomeKind.Interest => "Zinsen",
        IncomeKind.Bonus => "Bonus",
        IncomeKind.Mining => "Mining",
        IncomeKind.AirdropWithConsideration => "Airdrop mit Gegenleistung",
        IncomeKind.AirdropWithoutConsideration => "Airdrop ohne Gegenleistung",
        _ => k.ToString(),
    };

    public static string Futures(FuturesKind k) => k switch
    {
        FuturesKind.RealizedPnl => "Realisierter Gewinn/Verlust",
        FuturesKind.FundingFee => "Funding",
        FuturesKind.Liquidation => "Liquidation",
        FuturesKind.TradingFee => "Handelsgebühr",
        _ => k.ToString(),
    };

    public static string AccountType(AccountType t) => t switch
    {
        Domain.Ledger.AccountType.Exchange => "Börse",
        Domain.Ledger.AccountType.Broker => "Broker",
        Domain.Ledger.AccountType.Wallet => "Wallet",
        _ => t.ToString(),
    };

    public static string Regime(TaxRegime r) => r == TaxRegime.Alt ? "Altbestand" : "Neubestand";
}
