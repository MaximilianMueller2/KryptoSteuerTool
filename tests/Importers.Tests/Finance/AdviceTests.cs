using KryptoSteuer.Application.Finance;
using KryptoSteuer.Application.Finance.Advice;
using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Importers.Tests.Finance;

/// <summary>Finanzberater: Bilanz, Absicherung und Fahrplan; alle Daten sind erfunden.</summary>
public class AdviceTests
{
    private static readonly Guid Giro = Guid.NewGuid(), Depot = Guid.NewGuid();
    private static readonly DateOnly Today = new(2026, 12, 29);
    private int _ids;

    private static WealthPosition Position(WealthClass kind, string name, decimal? value, Guid? asset = null, string? coin = null, string? symbol = null, WealthBasis basis = WealthBasis.Bookings) =>
        new(kind, name, symbol, Depot, null, 1m, value, value, null, null, basis, AssetId: asset, Coin: coin);

    private static WealthView Wealth(params WealthPosition[] positions) =>
        new(default, 0m, [.. positions.GroupBy(p => p.Class).Select(g => new WealthGroup(g.Key, g.Sum(p => p.ValueEur ?? 0m), [.. g], []))], [], []);

    [Fact]
    public void Bilanz_ordnet_nach_Verfuegbarkeit_und_Klasse()
    {
        var (stock, fund) = (Guid.NewGuid(), Guid.NewGuid());
        var b = Balance.Of(Wealth(
            Position(WealthClass.Cash, "Girokonto", 5_000m), Position(WealthClass.Securities, "iShares MSCI World UCITS ETF", 20_000m, fund), Position(WealthClass.Securities, "Beispiel AG", 3_000m, stock),
            Position(WealthClass.Securities, "CoinShares Physical Bitcoin", 2_000m, coin: "BTC"), Position(WealthClass.Securities, "Xetra-Gold", 1_000m), Position(WealthClass.Securities, "Amundi Physical Gold ETC", 500m),
            Position(WealthClass.Securities, "Xtrackers EUR Overnight Rate Swap", 4_000m), Position(WealthClass.Securities, "iShares EUR Govt Bond 7-10yr", 2_500m), Position(WealthClass.Crypto, "Bitcoin", 2_000m, symbol: "BTC"),
            Position(WealthClass.Metals, "Krügerrand", 1_500m), Position(WealthClass.RealEstate, "Wohnung", 200_000m), Position(WealthClass.Debt, "Hauskredit", 150_000m), Position(WealthClass.Securities, "Ohne Kurs", null)),
            id => id == stock ? AssetClass.Stock : id == fund ? AssetClass.Etf : null);
        (b.Cash, b.Invested, b.Tied, b.Debts, b.Net).Should().Be((9_000m, 32_500m, 200_000m, 150_000m, 91_500m));
        b.Kinds.Should().Equal(new KindValue(MoneyKind.Cash, 9_000m), new(MoneyKind.Bonds, 2_500m), new(MoneyKind.Stocks, 23_000m), new(MoneyKind.Gold, 3_000m), new(MoneyKind.Crypto, 4_000m));
        // Der Coin zählt über Wallet und Wertpapier zusammen, der breite Fonds ist kein Klumpen.
        b.Lump.Should().Be(new Lump("Bitcoin", MoneyKind.Crypto, 4_000m, 4_000m / 41_500m));
        b.Unpriced.Should().Equal("Ohne Kurs");
    }

    [Fact]
    public void Stablecoins_und_offene_Futures_sind_kein_Klumpen()
    {
        var stable = Guid.NewGuid();
        var b = Balance.Of(Wealth(Position(WealthClass.Crypto, "Tether", 5_000m, stable, symbol: "USDT"), Position(WealthClass.Crypto, "Offene Futures", 900m, basis: WealthBasis.OpenFutures)), id => id == stable ? AssetClass.Stablecoin : null);
        (b.Invested, b.Lump).Should().Be((5_900m, null));
        Balance.Of(Wealth(), _ => null).Should().BeEquivalentTo(new BalanceView(0m, 0m, 0m, 0m, 0m, [], null, []));
    }

    private Payment Paid(string name, decimal amount, DateOnly day, string? purpose = null) => new($"p{_ids++}", Giro, day, amount) { Merchant = name, Purpose = purpose };

    private static SpendingView View(params Payment[] payments) => Spending.Build(payments, CategoryRules.Empty, Today, payments.Min(p => p.Day), 0, Today)!;

    [Fact]
    public void Versicherungen_erkennt_der_Text_und_die_eigene_Angabe_geht_vor()
    {
        var view = View(Paid("Beispiel Versicherung AG", -60m, new(2026, 3, 1), "Private Haftpflicht 2026"), Paid("Beispiel Versicherung AG", -40m, new(2026, 5, 1), "Kfz-Versicherung"), Paid("Beispiel Versicherung AG", -40m, new(2026, 11, 1), "Kfz-Haftpflicht"),
            Paid("Sonstige Versicherung", -120m, new(2026, 6, 1)), Paid("Handyversicherung Beispiel", -48m, new(2026, 7, 1)), Paid("Beispiel", -99m, new(2025, 6, 1), "Hausrat"), Paid("Supermarkt", -30m, new(2026, 6, 2)));
        var life = new LifeFacts(WorkKind.Employee, true, false, true);
        var p = Protection.Of(view, new(life, new Dictionary<CoverKind, bool> { [CoverKind.TermLife] = false }), []);
        p.Covers.Should().Equal(
            new Cover(CoverKind.Liability, CoverNeed.Must, CoverState.Has, false, new(2026, 3, 1), 60m), new Cover(CoverKind.Car, CoverNeed.Must, CoverState.Has, false, new(2026, 11, 1), 80m),
            new Cover(CoverKind.TermLife, CoverNeed.Must, CoverState.Missing, true, null, null), new Cover(CoverKind.Disability, CoverNeed.Advised, CoverState.Unknown, false, null, null),
            // Älter als ein Jahr sagt nichts mehr.
            new Cover(CoverKind.Household, CoverNeed.Optional, CoverState.Unknown, false, null, null));
        p.Small.Should().Equal(new SmallCover("Handyversicherung Beispiel", 48m));
        p.PerYear.Should().Be(308m);
        Protection.Of(view, AdviceNotes.Empty, []).Covers.Select(c => c.Kind).Should().Equal(CoverKind.Liability);
        Protection.Of(view, new(new(WorkKind.Retired, false, true, false)), []).Covers.Select(c => c.Kind).Should().Equal(CoverKind.Liability, CoverKind.Building, CoverKind.Household);
        Protection.Of(view, new(new(WorkKind.SelfEmployed, false, false, false)), []).Covers.Select(c => c.Kind).Should().Equal(CoverKind.Liability, CoverKind.Health, CoverKind.Disability, CoverKind.Household);
    }

    // Fahrplan: Ausgangspunkt ist jemand, bei dem alles stimmt.
    private static readonly BalanceView Fine = new(9_000m, 30_000m, 0m, 0m, 39_000m, [], null, []);
    private static readonly SavingView Saves = new(null, null, 3_000m, 0.2m, null, [], null, 1_000m, new(3_000m, 3_060m, 2_400m, 2_410m), 2);
    private static readonly ProtectionView Covered = new(new(WorkKind.Employee, false, false, false), [new(CoverKind.Liability, CoverNeed.Must, CoverState.Has, true, null, null), new(CoverKind.Household, CoverNeed.Optional, CoverState.Unknown, false, null, null)], [], 0m, []);
    private static ReserveState Reserve(decimal available) => new(available, 0m, available, available / 2_400m, 3, 7_200m, Math.Max(0m, 7_200m - available));
    private static GoalState Goal(bool? fits) => new(new(Guid.NewGuid(), "Reise", 1_000m, new(2027, 6, 1), 0m, Today, null), 0m, 1_000m, false, 200m, fits, null, false);
    private static BudgetView Budget(decimal? free = 600m, ReserveState? reserve = null, decimal fixedCosts = 1_000m, params GoalState[] goals) =>
        new(6, null, null, free is null ? new DateOnly(2027, 2, 1) : null, 3_000m, false, 3_000m, fixedCosts, 1_300m, 100m, 2_400m, free, 0m, 3, reserve ?? Reserve(7_500m), goals.Length > 0 ? goals : [Goal(true)]);

    private static CheckupView Look(BalanceView? balance = null, BudgetView? budget = null, SavingView? saving = null, ProtectionView? protection = null, double? inflation = 2, MixLevel? level = MixLevel.Balanced, AllocationView? plan = null) =>
        Checkup.Of(balance ?? Fine, budget ?? Budget(), saving ?? Saves, protection ?? Covered, inflation, level, plan);

    private static (CheckState, CheckReason) State(CheckupView view, CheckTopic topic) => view.Checks.Single(c => c.Topic == topic) is var c ? (c.State, c.Reason) : default;

    [Fact]
    public void Stimmt_alles_gibt_es_nichts_zu_tun()
    {
        var c = Look();
        c.Checks.Select(x => x.Topic).Should().Equal(Enum.GetValues<CheckTopic>());
        c.Checks.Should().OnlyContain(x => x.State == CheckState.Good && x.Reason == CheckReason.Fine);
        c.Next.Should().BeEmpty();
    }

    [Fact]
    public void Dringendes_steht_vorn_und_mehr_als_drei_Schritte_gibt_es_nie()
    {
        var c = Look(Fine with { Lump = new("Beispiel AG", MoneyKind.Stocks, 8_000m, 0.2m) }, Budget(600m, Reserve(1_000m), 2_000m, Goal(false)), Saves with { SavesAfter = 20 });
        State(c, CheckTopic.Safety).Should().Be((CheckState.Urgent, CheckReason.NoCushion));
        State(c, CheckTopic.Surplus).Should().Be((CheckState.Watch, CheckReason.HighFixed));
        State(c, CheckTopic.Investing).Should().Be((CheckState.Watch, CheckReason.Lump));
        State(c, CheckTopic.Routine).Should().Be((CheckState.Watch, CheckReason.SavesLate));
        c.Next.Should().Equal(CheckTopic.Safety, CheckTopic.Surplus, CheckTopic.Goals);
    }

    [Fact]
    public void Absicherung_nennt_den_wichtigsten_Grund()
    {
        ProtectionView With(params Cover[] covers) => Covered with { Covers = covers };
        var dear = Covered with { Debts = [new("Ratenkredit", 4_000m, 11m, 150m), new("Hauskredit", 90_000m, 2m, 700m)] };
        var c = Look(protection: dear).Checks.Single(x => x.Topic == CheckTopic.Safety);
        (c.State, c.Reason, c.Value, c.Name).Should().Be((CheckState.Urgent, CheckReason.DearDebt, 11m, "Ratenkredit"));
        State(Look(protection: Covered with { Debts = [new("Hauskredit", 90_000m, 2m, 700m)] }), CheckTopic.Safety).Item1.Should().Be(CheckState.Good);
        Look(protection: With(new Cover(CoverKind.TermLife, CoverNeed.Must, CoverState.Missing, true, null, null))).Checks[2].Covers.Should().Equal(CoverKind.TermLife);
        State(Look(protection: With(new Cover(CoverKind.Disability, CoverNeed.Advised, CoverState.Missing, true, null, null))), CheckTopic.Safety).Should().Be((CheckState.Watch, CheckReason.CoverMissing));
        State(Look(protection: With(new Cover(CoverKind.Liability, CoverNeed.Must, CoverState.Unknown, false, null, null))), CheckTopic.Safety).Should().Be((CheckState.Open, CheckReason.CoversOpen));
        State(Look(budget: Budget(reserve: Reserve(5_000m))), CheckTopic.Safety).Should().Be((CheckState.Watch, CheckReason.ReserveShort));
    }

    [Fact]
    public void Ueberschuss_und_Wachstum_werden_an_den_eigenen_Zahlen_gemessen()
    {
        State(Look(budget: Budget(-50m)), CheckTopic.Surplus).Should().Be((CheckState.Urgent, CheckReason.NothingLeft));
        State(Look(saving: Saves with { Percent = 30m }), CheckTopic.Surplus).Should().Be((CheckState.Watch, CheckReason.BelowAgreement));
        State(Look(saving: Saves with { Usual = 0.05m }), CheckTopic.Surplus).Should().Be((CheckState.Watch, CheckReason.LowRate));
        State(Look(saving: Saves with { SavesAfter = null }), CheckTopic.Routine).Should().Be((CheckState.Watch, CheckReason.NoRoutine));
        State(Look(saving: Saves with { Drift = new(3_000m, 3_300m, 2_400m, 2_600m) }), CheckTopic.Growth).Should().Be((CheckState.Watch, CheckReason.Creep));
        State(Look(saving: Saves with { Drift = new(3_000m, 3_000m, 2_400m, 2_400m) }, inflation: 5), CheckTopic.Growth).Should().Be((CheckState.Watch, CheckReason.IncomeBehind));
        State(Look(saving: Saves with { Drift = new(3_000m, 3_000m, 2_400m, 2_400m) }, inflation: null), CheckTopic.Growth).Should().Be((CheckState.Good, CheckReason.Fine));
    }

    [Fact]
    public void Was_die_App_noch_nicht_weiss_bleibt_offen_statt_schlecht()
    {
        var c = Look(budget: Budget(null, new(5_000m, 0m, 5_000m, null, 3, null, null)), saving: Saves with { Drift = null, Usual = null, SavesAfter = null }, balance: new(0m, 0m, 0m, 0m, 0m, [], null, []));
        c.Checks.Where(x => x.Topic != CheckTopic.Goals).Should().OnlyContain(x => x.State == CheckState.Open);
        c.Checks[1].ReadyFrom.Should().Be(new DateOnly(2027, 2, 1));
        State(Look(budget: Budget() with { Goals = [] }), CheckTopic.Goals).Should().Be((CheckState.Open, CheckReason.NoGoals));
        State(Look(budget: Budget(reserve: Reserve(12_000m))), CheckTopic.Investing).Should().Be((CheckState.Watch, CheckReason.Idle));
        // Wer bewusst beim Tagesgeld bleibt, wird nicht gedrängt.
        State(Look(budget: Budget(reserve: Reserve(12_000m)), level: MixLevel.Savings), CheckTopic.Investing).Should().Be((CheckState.Good, CheckReason.Fine));
        State(Look(level: null), CheckTopic.Investing).Should().Be((CheckState.Open, CheckReason.NoProfile));
        var off = Look(plan: new(20_000m, [new(MoneyKind.Stocks, 18_000m, 0.9m, 0.4m, 0m, 0m)], false, 0m, 0m, 0m, 0m, null, MoneyKind.Stocks, null)).Checks.Single(x => x.Topic == CheckTopic.Investing);
        (off.State, off.Reason, off.Value, off.Target, off.Name).Should().Be((CheckState.Watch, CheckReason.OffPlan, 0.9m, 0.4m, "Stocks"));
    }
}
