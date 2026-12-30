using System.Text.RegularExpressions;
using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Application.Finance.Advice;

/// <summary>Arten von Geld und Angelegtem. <see cref="Cash"/> umfasst auch Geldmarktfonds, <see cref="Gold"/> alle Edelmetalle.</summary>
public enum MoneyKind { Cash, Bonds, Stocks, Gold, Crypto }

public sealed record KindValue(MoneyKind Kind, decimal Value);

/// <summary>Vermögensbilanz.</summary>
/// <param name="Cash">Sofort verfügbar.</param>
/// <param name="Invested">Angelegt und meist in Tagen verkäuflich.</param>
/// <param name="Tied">Gebunden: Immobilien und sonstiger Besitz.</param>
/// <param name="Debts">Schulden als positiver Betrag.</param>
/// <param name="Kinds">Geld und Angelegtes je Klasse; leere fehlen.</param>
/// <param name="Unpriced">Ohne bekannten Wert, nicht mitgezählt.</param>
public sealed record BalanceView(decimal Cash, decimal Invested, decimal Tied, decimal Debts, decimal Net, IReadOnlyList<KindValue> Kinds, IReadOnlyList<string> Unpriced)
{
    public decimal Of(MoneyKind kind) => Kinds.FirstOrDefault(k => k.Kind == kind)?.Value ?? 0m;
}

/// <summary>Ordnet das Vermögen nach Verfügbarkeit und Klasse, ohne es zu beurteilen. Fonds auf einen Coin zählen als Krypto, Gold-Fonds als Gold. Reine Funktion.</summary>
public static partial class Balance
{
    [GeneratedRegex(@"\b(overnight|money market|geldmarkt|€str|estr|ultrashort)\b", RegexOptions.IgnoreCase)]
    private static partial Regex MoneyMarket();

    public static BalanceView Of(WealthView wealth)
    {
        var positions = wealth.Groups.SelectMany(g => g.Positions).ToList();
        var known = positions.Where(p => p.ValueEur is not null).ToList();
        decimal Sum(params WealthClass[] classes) => known.Where(p => classes.Contains(p.Class)).Sum(p => p.ValueEur!.Value);
        var money = known.Where(p => p.Class is WealthClass.Cash or WealthClass.Crypto or WealthClass.Securities or WealthClass.Metals).Select(p => (Position: p, Kind: KindOf(p))).ToList();
        var kinds = money.GroupBy(m => m.Kind).Select(g => new KindValue(g.Key, g.Sum(m => m.Position.ValueEur!.Value))).Where(k => k.Value > 0).OrderBy(k => k.Kind).ToList();
        var (cash, all) = (kinds.FirstOrDefault(k => k.Kind == MoneyKind.Cash)?.Value ?? 0m, kinds.Sum(k => k.Value));
        var (tied, debts) = (Sum(WealthClass.RealEstate, WealthClass.Other), Sum(WealthClass.Debt));
        return new(cash, all - cash, tied, debts, all + tied - debts, kinds,
            [.. positions.Where(p => p.ValueEur is null).Select(p => p.Name).Distinct()]);
    }

    private static MoneyKind KindOf(WealthPosition p) => p.Class switch
    {
        WealthClass.Cash => MoneyKind.Cash,
        WealthClass.Crypto => MoneyKind.Crypto,
        WealthClass.Metals => MoneyKind.Gold,
        _ when p.Coin is not null || CoinProducts.CoinOf(p.Name) is not null => MoneyKind.Crypto,
        _ when DepotLens.IsMetal(p.Name) => MoneyKind.Gold,
        _ when MoneyMarket().IsMatch(p.Name) => MoneyKind.Cash,
        _ when DepotLens.IsBond(p.Name) => MoneyKind.Bonds,
        _ => MoneyKind.Stocks,
    };
}
