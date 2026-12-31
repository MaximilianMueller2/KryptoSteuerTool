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

    public static string Opening(OpeningRecord o, bool automatic) => o.Origin switch
    {
        OpeningOrigin.MissingRows => "Bestand steigt laut Datei ohne Buchung. ",
        OpeningOrigin.OtherArea => "Umbuchung aus einem Bereich der Plattform, der nicht im Export steht. ",
        OpeningOrigin.FuturesWallet => "Guthaben im Futures-Bereich laut Kontostand der Datei. ",
        OpeningOrigin.ReviewedBooking => "Zugang aus einer Buchung ohne Gegenbuchung. ",
        OpeningOrigin.Unexplained => "Herkunft in den Daten nicht erkennbar. ",
        _ => "",
    } + Basis(o, automatic);

    private static string Basis(OpeningRecord o, bool automatic) => o.Purchase switch
    {
        { AcquiredAtUtc: not null, CostEur: not null } => "Kaufdatum und Kaufpreis laut Angabe des Steuerpflichtigen",
        { AcquiredAtUtc: not null } => $"Kaufdatum laut Angabe des Steuerpflichtigen; Kosten: {o.PriceSource}",
        { CostEur: 0 } => "Kein Kaufbeleg: Anschaffungskosten 0 EUR (ungünstigste Annahme)",
        { CostEur: not null } => "Kaufpreis laut Angabe des Steuerpflichtigen; Kaufdatum unbekannt, angesetzt mit dem ersten Nachweis",
        _ when automatic => $"USD-Stablecoin, Wert am ersten Nachweis: {o.PriceSource}",
        _ => $"Schätzung: Wert am ersten Nachweis; {o.PriceSource}",
    };

    public static string AuditEntity(string entityType) => entityType switch
    {
        nameof(ReviewDecision) => "Entscheidung im Prüfschritt",
        nameof(OpeningBalanceDecision) => "Anfangsbestand",
        nameof(TaxRun) => "Krypto-Report",
        _ => entityType,
    };

    public static string AccountType(AccountType t) => t switch
    {
        Domain.Ledger.AccountType.Exchange => "Börse",
        Domain.Ledger.AccountType.Broker => "Broker",
        Domain.Ledger.AccountType.Wallet => "Wallet",
        Domain.Ledger.AccountType.Bank => "Bankkonto",
        _ => t.ToString(),
    };

    public static string Regime(TaxRegime r) => r == TaxRegime.Alt ? "Altbestand" : "Neubestand";
}
