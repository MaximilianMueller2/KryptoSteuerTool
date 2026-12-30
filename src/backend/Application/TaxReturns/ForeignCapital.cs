using KryptoSteuer.Application.Securities;
using KryptoSteuer.TaxEngine.Securities;

namespace KryptoSteuer.Application.TaxReturns;

/// <summary>
/// Kapitalerträge aus Depots ohne deutschen Steuerabzug, in EUR; Fonds vor Teilfreistellung. Eigene Eintragungen gehen vor, sonst gelten die Buchungen.
/// </summary>
public sealed record ForeignCapital(decimal Income, decimal StockGains, decimal StockLosses, decimal OtherLosses, IReadOnlyList<FundYear> Funds)
{
    public static readonly ForeignCapital None = new(0m, 0m, 0m, 0m, []);

    public bool Any => this is not { Income: 0m, StockGains: 0m, StockLosses: 0m, OtherLosses: 0m, Funds.Count: 0 };

    /// <summary>Anlage KAP, ohne Fonds.</summary>
    public decimal Net => Income + StockGains - StockLosses;

    public decimal FundsTaxable => Funds.Sum(f => f.Taxable);

    /// <summary>Hat der Nutzer Werte zu Depots ohne Steuerabzug selbst eingetragen?</summary>
    public static bool Stated(ReturnInputs i) =>
        i is not { ForeignIncome: null, ForeignStockGains: null, ForeignStockLosses: null, ForeignFundDistributions: null, ForeignFundGains: null };

    public static ForeignCapital Of(ReturnInputs i, CryptoFacts facts)
    {
        if (!Stated(i)) return facts.Securities?.Foreign ?? None;
        var gains = i.ForeignFundGains ?? 0m;
        IReadOnlyList<FundYear> funds = i is { ForeignFundDistributions: null or 0m } && gains == 0m ? []
            : [new(SecurityKind.EquityFund, i.ForeignFundDistributions ?? 0m, 0m, Math.Max(0m, gains), Math.Max(0m, -gains))];
        return new(i.ForeignIncome ?? 0m, i.ForeignStockGains ?? 0m, i.ForeignStockLosses ?? 0m, 0m, funds);
    }
}

/// <summary>Was die Wertpapier-Buchungen zur Steuererklärung beitragen.</summary>
/// <param name="ForeignAccounts">Depots, deren Werte in <paramref name="Foreign"/> stecken.</param>
/// <param name="PrivateSales">Papiere mit Lieferanspruch, innerhalb eines Jahres verkauft (§ 23 EStG).</param>
/// <param name="DomesticIncome">Erträge der Depots mit Steuerbescheinigung nach den Buchungen, nur zum Vergleich.</param>
/// <param name="OpenNeeded">Offene Punkte, ohne die etwas in der Erklärung fehlt.</param>
/// <param name="OpenCompare">Offene Punkte, die nur den Vergleich ungenau machen.</param>
public sealed record SecurityFacts(
    ForeignCapital Foreign, IReadOnlyList<string> ForeignAccounts, decimal PrivateSales, IReadOnlyList<string> DomesticAccounts, decimal DomesticIncome, int OpenNeeded, int OpenCompare, bool LossOffsetOpen)
{
    public static SecurityFacts? From(SecurityYearView v)
    {
        if (v.Accounts.Count == 0) return null;
        static decimal R(decimal x) => Math.Round(x, 2, MidpointRounding.AwayFromZero);
        var foreign = v.Accounts.Where(a => !a.WithholdsTax).ToList();
        var domestic = v.Accounts.Where(a => a.WithholdsTax && a.Values is not { Dividends: 0m, Interest: 0m, StockGains: 0m, StockLosses: 0m, OtherGains: 0m, OtherLosses: 0m, Funds.Count: 0 }).ToList();
        decimal Sum(Func<SecurityYear, decimal> of) => R(foreign.Sum(a => of(a.Values)));
        var capital = new ForeignCapital(Sum(y => y.Dividends + y.Interest + y.OtherGains - y.OtherLosses), Sum(y => y.StockGains), Sum(y => y.StockLosses), Sum(y => y.OtherLosses),
            [.. foreign.SelectMany(a => a.Values.Funds).GroupBy(f => f.Kind).OrderBy(g => g.Key).Select(g => new FundYear(g.Key, R(g.Sum(f => f.Distributions)), R(g.Sum(f => f.Advance)), R(g.Sum(f => f.Gains)), R(g.Sum(f => f.Losses))))]);
        return new(capital, capital.Any ? [.. foreign.Select(a => a.Account)] : [], R(v.Accounts.Sum(a => a.Values.PrivateSales)), [.. domestic.Select(a => a.Account)], R(domestic.Sum(a => a.Values.Income)),
            v.Questions.Count(q => q.Needed), v.Questions.Count(q => !q.Needed), v.LossOffsetOpen);
    }
}
