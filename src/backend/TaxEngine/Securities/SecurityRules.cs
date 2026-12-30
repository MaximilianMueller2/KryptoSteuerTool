namespace KryptoSteuer.TaxEngine.Securities;

/// <summary>Feste Werte für Wertpapiere; Fundstellen in docs/36-wertpapiere.md.</summary>
public static class SecurityRules
{
    /// <summary>Kapitalertragsteuer 25 % und darauf 5,5 % Solidaritätszuschlag, ohne Kirchensteuer.</summary>
    public const decimal FlatRate = 0.26375m;

    /// <summary>Letztes Jahr, für das Aktienverluste nur Aktiengewinne mindern: Das Bundesverfassungsgericht hält die Regel für unvereinbar mit dem Grundgesetz und lässt sie längstens bis zum 31.12.2027 weiter gelten (2 BvL 3/21).</summary>
    public const int StockLossRuleUntil = 2027;

    private const decimal BaseShare = 0.70m;

    /// <summary>Basiszins des Bundesfinanzministeriums nach § 18 Abs. 4 InvStG, in Prozent.</summary>
    private static readonly Dictionary<int, decimal> BaseRates = new()
    {
        [2018] = 0.87m, [2019] = 0.52m, [2020] = 0.07m, [2021] = -0.45m, [2022] = -0.05m, [2023] = 2.55m, [2024] = 2.29m, [2025] = 2.53m, [2026] = 3.20m,
    };

    /// <summary><c>null</c>, solange der Wert für das Jahr nicht eingetragen ist.</summary>
    public static decimal? BaseRate(int year) => BaseRates.TryGetValue(year, out var rate) ? rate : null;

    public static bool IsFund(SecurityKind kind) =>
        kind is SecurityKind.EquityFund or SecurityKind.MixedFund or SecurityKind.PropertyFund or SecurityKind.ForeignPropertyFund or SecurityKind.OtherFund;

    /// <summary>Teilfreistellung für Privatanleger (§ 20 Abs. 1 bis 3 InvStG).</summary>
    public static decimal ExemptShare(SecurityKind kind) => kind switch
    {
        SecurityKind.EquityFund => 0.30m, SecurityKind.MixedFund => 0.15m, SecurityKind.PropertyFund => 0.60m, SecurityKind.ForeignPropertyFund => 0.80m, _ => 0m,
    };

    /// <summary>Vorabpauschale eines Anteils, der das ganze Jahr gehalten wurde: Basisertrag, höchstens die Wertsteigerung samt Ausschüttungen, abzüglich der Ausschüttungen.</summary>
    public static decimal AdvancePerShare(FundPrice price, decimal baseRate, decimal distributions)
    {
        var baseYield = price.Start * BaseShare * Math.Max(0m, baseRate) / 100m;
        return Math.Max(0m, Math.Min(baseYield, Math.Max(0m, price.End - price.Start + distributions)) - distributions);
    }
}
