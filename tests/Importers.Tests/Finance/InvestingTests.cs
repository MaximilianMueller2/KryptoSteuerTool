using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Finance;
using KryptoSteuer.Application.Finance.Advice;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Importers.Tests.Finance;

/// <summary>„Wie lege ich an?“: Risikoprofil, gemessene Stufen, Verhalten, Aufteilung und Marktlage; alle Daten sind erfunden.</summary>
public class InvestingTests
{
    private static readonly DateOnly Today = new(2026, 12, 30), Start = new(2000, 1, 1);
    private static readonly RiskAnswers Bold = new(Horizon.VeryLong, Reaction.Wait, Bearable.Half, Experience.Years, Steadiness.Safe);

    [Fact]
    public void Die_vorsichtigste_Antwort_bestimmt_die_Stufe()
    {
        (RiskProfile.Of(Bold, null).Level, RiskProfile.Of(Bold, null).Limits.Count).Should().Be((MixLevel.Bold, 0));
        var p = RiskProfile.Of(Bold with { Horizon = Horizon.Middle, Reaction = Reaction.SellAll }, null);
        p.Level.Should().Be(MixLevel.Cautious);
        p.Limits.Should().Equal(RiskQuestion.Horizon, RiskQuestion.Reaction);
        RiskProfile.Of(Bold with { Horizon = Horizon.Short }, null).Level.Should().Be(MixLevel.Savings);
        RiskProfile.Of(Bold with { Income = Steadiness.Shaky }, null).Level.Should().Be(MixLevel.Balanced);
        // Die eigene Wahl geht vor, der Vorschlag bleibt sichtbar.
        (RiskProfile.Of(Bold, MixLevel.Cautious).Level, RiskProfile.Of(Bold, MixLevel.Cautious).Suggested).Should().Be((MixLevel.Cautious, MixLevel.Bold));
        RiskProfile.Of(null, null).Level.Should().BeNull();
    }

    private static List<(DateOnly, double)> World(Func<int, double> factor, int months = 300)
    {
        var levels = new List<(DateOnly, double)> { (Start, 1) };
        for (var i = 1; i <= months; i++) levels.Add((Start.AddMonths(i), levels[^1].Item2 * factor(i)));
        return levels;
    }

    private static List<SeriesPoint> Monthly(Func<int, decimal> value, int months = 301, int from = 0) => [.. Enumerable.Range(from, months - from).Select(i => new SeriesPoint(Start.AddMonths(i), value(i)))];

    private static MixInput Input(Func<int, double> world) => new(World(world), Monthly(_ => 3m), Monthly(_ => 2m), Monthly(_ => 100m), Monthly(i => 50m, from: 60), Monthly(_ => 1m));

    [Fact]
    public void Ohne_Schwankung_bringt_jede_Stufe_den_gewichteten_Ertrag()
    {
        var m = Mixes.Measure(Input(_ => 1.005))!;
        (m.From, m.To, m.Months).Should().Be((Start, Start.AddMonths(300), 300));
        MixRecord Of(MixLevel level) => m.Mixes.Single(x => x.Level == level);
        Of(MixLevel.Savings).Growth.Should().BeApproximately(Math.Pow(1 + 2 / 1200.0, 12) - 1, 1e-9);
        // Bei gleichem Zins bringt das Papier genau diesen Zins.
        var bond = Math.Pow(1.03, 1 / 12.0);
        var year = 0.2 * Math.Pow(1.005, 12) + 0.35 * Math.Pow(bond, 12) + 0.4 * Math.Pow(1 + 2 / 1200.0, 12) + 0.05;
        Of(MixLevel.Cautious).Growth.Should().BeApproximately(year - 1, 1e-9);
        m.Mixes.Should().OnlyContain(x => x.Fall == 0 && x.Losses.All(l => l == 0) && Math.Abs(x.Weights.Stocks + x.Weights.Bonds + x.Weights.Cash + x.Weights.Gold - 1) < 1e-9);
        Of(MixLevel.Bold).OneOff.Better.Should().Be(1);
    }

    [Fact]
    public void Ein_Einbruch_trifft_hoehere_Stufen_staerker_und_Raten_mildern_ihn()
    {
        var m = Mixes.Measure(Input(i => i is > 100 and <= 110 ? 0.94 : 1.006))!;
        m.Mixes.Select(x => x.Fall).Should().BeInAscendingOrder();
        var bold = m.Mixes.Single(x => x.Level == MixLevel.Bold);
        // Nach zehn Jahren hatte sich jeder Beginn erholt; auf dem Tagesgeld gab es nie einen Verlust.
        bold.Losses[0].Should().BeGreaterThan(0);
        bold.Losses[3].Should().Be(0);
        m.Mixes.Single(x => x.Level == MixLevel.Savings).Losses.Should().OnlyContain(l => l == 0);
        bold.OneOff.WorstNow.Should().BeLessThan(bold.OneOff.WorstSplit);
    }

    [Fact]
    public void Zu_kurze_oder_lueckenhafte_Geschichte_gibt_keine_Zahl()
    {
        Mixes.Measure(Input(_ => 1.005) with { LongRate = Monthly(_ => 3m, 200) }).Should().BeNull();
        // Amtliche Zinsen kommen später als Kurse.
        Mixes.Measure(Input(_ => 1.005) with { LongRate = Monthly(_ => 3m, 299) })!.Months.Should().Be(300);
        Mixes.Measure(Input(_ => 1.005) with { World = [] }).Should().BeNull();
    }

    private static readonly Asset Eur = new() { Symbol = "EUR", Name = "Euro", Class = AssetClass.Fiat }, Fund = new() { Symbol = "F", Name = "Fonds", Class = AssetClass.Etf };
    private static readonly Dictionary<Guid, Asset> Assets = new() { [Eur.Id] = Eur, [Fund.Id] = Fund };

    private static Transaction Trade(TransactionType type, DateOnly day, decimal eur)
    {
        var t = new Transaction { AccountId = Guid.NewGuid(), Type = type, TimestampUtc = new(day, new(12, 0), TimeSpan.Zero), Status = TransactionStatus.Ok, Source = "test" };
        if (type is TransactionType.Buy or TransactionType.Sell)
        {
            var (money, paper) = type == TransactionType.Buy ? (LegDirection.Out, LegDirection.In) : (LegDirection.In, LegDirection.Out);
            t.Legs.AddRange([new() { AssetId = Eur.Id, Amount = eur, Direction = money }, new() { AssetId = Fund.Id, Amount = 1m, Direction = paper }]);
        }

        return t;
    }

    [Fact]
    public void Verhalten_zeigt_sich_in_schwachen_Monaten()
    {
        var world = World(i => i is >= 290 and < 294 ? 0.92 : 1.01);
        var (dip, calm) = (Start.AddMonths(292), Start.AddMonths(200));
        Transaction[] trades = [Trade(TransactionType.Sell, dip, 900m), Trade(TransactionType.Buy, dip.AddMonths(1), 300m), Trade(TransactionType.Buy, calm, 5_000m)];
        Conduct.Of(trades, Assets, world, Bold, Today).Should().Be(new ConductView(0, 2, 300m, 900m, true));
        Conduct.Of(trades, Assets, world, Bold with { Reaction = Reaction.SellSome }, Today)!.Contradicts.Should().BeFalse();
        // Ein einzelner Monat sagt nichts.
        Conduct.Of(trades[..1], Assets, world, Bold, Today).Should().BeNull();
        Conduct.Of([Trade(TransactionType.FuturesPnL, new(2026, 12, 2), 0m), Trade(TransactionType.FundingFee, new(2026, 12, 9), 0m), Trade(TransactionType.Liquidation, new(2026, 3, 9), 0m), Trade(TransactionType.FuturesPnL, new(2025, 3, 9), 0m)], Assets, world, Bold, Today)!
            .FuturesMonths.Should().Be(2);
    }

    private static BalanceView Has(decimal cash = 0m, decimal bonds = 0m, decimal stocks = 0m, decimal gold = 0m, decimal crypto = 0m) =>
        new(cash, bonds + stocks + gold + crypto, 0m, 0m, 0m, [new(MoneyKind.Cash, cash), new(MoneyKind.Bonds, bonds), new(MoneyKind.Stocks, stocks), new(MoneyKind.Gold, gold), new(MoneyKind.Crypto, crypto)], null, []);

    private static BudgetView Budget(decimal cash, decimal free = 400m, IReadOnlyList<GoalState>? goals = null, IReadOnlyList<MoneyStep>? steps = null) =>
        new(12, null, null, null, 3_000m, false, 3_000m, 1_000m, 900m, 100m, 2_000m, free, 0m, 3, new(cash, 0m, cash, cash / 2_000m, 3, 6_000m, Math.Max(0m, 6_000m - cash)), goals ?? [])
        { Steps = steps ?? [new(MoneyStepKind.Invest, null, null, free, new(2026, 12, 1), null)] };

    private static GoalState Goal(DateOnly? by, decimal missing) => new(new(Guid.NewGuid(), "Reise", missing, by, 0m, Today, null), 0m, missing, false, 100m, true, null, false);
    private static decimal Monthly(AllocationView plan, MoneyKind kind) => plan.Rows.FirstOrDefault(r => r.Kind == kind)?.PerMonth ?? 0m;

    [Fact]
    public void Neues_Geld_geht_in_die_Luecken_und_verkauft_wird_nie()
    {
        var p = Allocation.Of(Has(6_000m, 0m, 20_000m, 0m, 0m), Budget(6_000m), [], MixLevel.Growth, null, Today)!;
        (p.Base, p.Once, p.PerMonth, p.Simple, p.Off).Should().Be((20_000m, 0m, 400m, false, MoneyKind.Stocks));
        // Aktien sind schon zu viel, also bekommen sie nichts.
        (Monthly(p, MoneyKind.Stocks), Monthly(p, MoneyKind.Bonds), Monthly(p, MoneyKind.Gold), Monthly(p, MoneyKind.Cash)).Should().Be((0m, 250m, 100m, 50m));
        // 20.000 € sind 60 % von 33.333 €: 13.333 € fehlen, 400 € im Monat.
        p.Months.Should().Be(34);
        p.Rows.Should().OnlyContain(r => r.PerMonth >= 0 && r.Once >= 0);
        p.Rows.Sum(r => r.Target).Should().Be(1m);
    }

    [Fact]
    public void Guthaben_ueber_der_Reserve_geht_erst_in_Schulden_und_nahe_Ziele()
    {
        var goals = new[] { Goal(new(2027, 12, 1), 2_000m), Goal(new(2040, 1, 1), 9_000m) };
        var p = Allocation.Of(Has(30_000m), Budget(30_000m, goals: goals), [new("Teuer", 4_000m, 9m, 100m), new("Haus", 90_000m, 2m, 500m)], MixLevel.Balanced, null, Today)!;
        (p.Repay, p.ForGoals, p.Base).Should().Be((4_000m, 2_000m, 18_000m));
        // 15 % bleiben als Tagesgeld liegen.
        p.Once.Should().Be(15_300m);
        p.Rows.Sum(r => r.Once).Should().Be(15_300m);
        p.Rows.Single(r => r.Kind == MoneyKind.Cash).Once.Should().Be(0m);
        Allocation.FormsOf(Budget(0m, goals: [.. goals, Goal(new(2031, 1, 1), 1_000m), Goal(null, 5m)]), MixLevel.Balanced, Today).Select(f => f.Level).Should().Equal(MixLevel.Savings, MixLevel.Balanced, MixLevel.Cautious);
        Allocation.FormsOf(Budget(0m, goals: goals), null, Today).Select(f => f.Level).Should().Equal(MixLevel.Savings, null);
    }

    [Fact]
    public void Krypto_wird_nie_von_selbst_vorgeschlagen()
    {
        decimal Target(AllocationView? p) => p!.Rows.FirstOrDefault(r => r.Kind == MoneyKind.Crypto)?.Target ?? 0m;
        Target(Allocation.Of(Has(6_000m, stocks: 20_000m), Budget(6_000m), [], MixLevel.Bold, null, Today)).Should().Be(0m);
        Target(Allocation.Of(Has(6_000m, stocks: 10_000m, crypto: 10_000m), Budget(6_000m), [], MixLevel.Bold, null, Today)).Should().Be(0.05m);
        Target(Allocation.Of(Has(6_000m, stocks: 20_000m), Budget(6_000m), [], MixLevel.Bold, 0.1m, Today)).Should().Be(0.1m);
        var none = Allocation.Of(Has(6_000m, stocks: 10_000m, crypto: 10_000m), Budget(6_000m), [], MixLevel.Savings, 0.1m, Today)!;
        // Ohne Verkauf kommt der Anteil nie auf null.
        (Target(none), none.Months, Monthly(none, MoneyKind.Cash)).Should().Be((0m, null, 400m));
    }

    [Fact]
    public void Kleine_Betraege_bleiben_einfach_und_Unbekanntes_bleibt_offen()
    {
        var p = Allocation.Of(Has(2_000m, stocks: 1_000m), Budget(2_000m, 60m), [], MixLevel.Balanced, null, Today)!;
        p.Simple.Should().BeTrue();
        p.Rows.Select(r => (r.Kind, r.Target)).Should().Equal((MoneyKind.Cash, 0.6m), (MoneyKind.Stocks, 0.4m));
        p.Rows.Sum(r => r.PerMonth).Should().Be(60m);
        Allocation.Of(Has(2_000m), Budget(2_000m) with { Reserve = null }, [], MixLevel.Balanced, null, Today).Should().BeNull();
        var later = Allocation.Of(Has(1_000m, stocks: 9_000m), Budget(1_000m, steps: [new(MoneyStepKind.Reserve, null, 5_000m, 400m, new(2026, 12, 1), new(2028, 1, 1)), new(MoneyStepKind.Invest, null, null, 130m, new(2027, 12, 1), null)]), [], MixLevel.Balanced, null, Today)!;
        (later.PerMonth, later.From).Should().Be((400m, new DateOnly(2027, 12, 1)));
        Allocation.Of(Has(1_000m), Budget(1_000m, steps: []), [], MixLevel.Balanced, null, Today)!.From.Should().BeNull();
    }

    [Fact]
    public void Marktlage_misst_am_eigenen_Verlauf()
    {
        List<SeriesPoint> Days(Func<int, double> price, int count = 7 * 500) => [.. Enumerable.Range(0, count).Select(i => new SeriesPoint(Today.AddDays(i - count + 1), (decimal)price(i)))];
        var crash = MarketNotes.Of(MoneyKind.Stocks, Days(i => i < 3_400 ? 100 + i * 0.02 : 100), null)!;
        crash.Mood.Should().Be(MarketMood.Cheap);
        crash.FromHigh.Should().BeLessThan(-0.3);
        MarketNotes.Of(MoneyKind.Stocks, Days(i => i < 3_400 ? 100 : 100 + (i - 3_400)), null)!.Mood.Should().Be(MarketMood.Far);
        MarketNotes.Of(MoneyKind.Stocks, Days(_ => 100, 1_000), null).Should().BeNull();
    }
}
