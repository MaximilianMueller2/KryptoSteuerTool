using KryptoSteuer.Application.Finance;
using KryptoSteuer.Application.Finance.Advice;
using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Importers.Tests.Finance;

/// <summary>Bilanz, Versicherungen und Fahrplan; alle Daten sind erfunden.</summary>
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
        var b = Balance.Of(Wealth(
            Position(WealthClass.Cash, "Girokonto", 5_000m), Position(WealthClass.Securities, "iShares MSCI World UCITS ETF", 20_000m), Position(WealthClass.Securities, "Beispiel AG", 3_000m),
            Position(WealthClass.Securities, "CoinShares Physical Bitcoin", 2_000m, coin: "BTC"), Position(WealthClass.Securities, "Xetra-Gold", 1_000m), Position(WealthClass.Securities, "Amundi Physical Gold ETC", 500m),
            Position(WealthClass.Securities, "Xtrackers EUR Overnight Rate Swap", 4_000m), Position(WealthClass.Securities, "iShares EUR Govt Bond 7-10yr", 2_500m), Position(WealthClass.Crypto, "Bitcoin", 2_000m, symbol: "BTC"),
            Position(WealthClass.Metals, "Krügerrand", 1_500m), Position(WealthClass.RealEstate, "Wohnung", 200_000m), Position(WealthClass.Debt, "Hauskredit", 150_000m), Position(WealthClass.Securities, "Ohne Kurs", null)));
        (b.Cash, b.Invested, b.Tied, b.Debts, b.Net).Should().Be((9_000m, 32_500m, 200_000m, 150_000m, 91_500m));
        b.Kinds.Should().Equal(new KindValue(MoneyKind.Cash, 9_000m), new(MoneyKind.Bonds, 2_500m), new(MoneyKind.Stocks, 23_000m), new(MoneyKind.Gold, 3_000m), new(MoneyKind.Crypto, 4_000m));
        b.Unpriced.Should().Equal("Ohne Kurs");
    }

    [Fact]
    public void Ohne_Vermoegen_ist_die_Bilanz_leer() => Balance.Of(Wealth()).Should().BeEquivalentTo(new BalanceView(0m, 0m, 0m, 0m, 0m, [], []));

    private Payment Paid(string name, decimal amount, DateOnly day, string? purpose = null) => new($"p{_ids++}", Giro, day, amount) { Merchant = name, Purpose = purpose };

    private static SpendingView View(params Payment[] payments) => Spending.Build(payments, CategoryRules.Empty, Today, payments.Min(p => p.Day), 0, Today)!;

    [Fact]
    public void Versicherungen_erkennt_der_Text_und_die_eigene_Angabe_geht_vor()
    {
        var view = View(Paid("Beispiel Versicherung AG", -60m, new(2026, 3, 1), "Private Haftpflicht 2026"), Paid("Beispiel Versicherung AG", -40m, new(2026, 5, 1), "Kfz-Versicherung"), Paid("Beispiel Versicherung AG", -40m, new(2026, 11, 1), "Kfz-Haftpflicht"),
            Paid("Sonstige Versicherung", -120m, new(2026, 6, 1)), Paid("Handyversicherung Beispiel", -48m, new(2026, 7, 1)), Paid("Beispiel", -99m, new(2025, 6, 1), "Hausrat"), Paid("Supermarkt", -30m, new(2026, 6, 2)));
        var p = Protection.Of(view, new(new Dictionary<CoverKind, bool> { [CoverKind.TermLife] = false }), []);
        // Alle Arten stehen für jeden da: Welche jemand braucht, sagt die App nicht.
        p.Covers.Select(c => c.Kind).Should().Equal(Enum.GetValues<CoverKind>());
        p.Covers.Where(c => c.State != CoverState.Unknown).Should().BeEquivalentTo([
            new Cover(CoverKind.Liability, CoverState.Has, false, new(2026, 3, 1), 60m), new Cover(CoverKind.Car, CoverState.Has, false, new(2026, 11, 1), 80m), new Cover(CoverKind.TermLife, CoverState.Missing, true, null, null)]);
        // Älter als ein Jahr sagt nichts mehr.
        p.Covers.Single(c => c.Kind == CoverKind.Household).Should().Be(new Cover(CoverKind.Household, CoverState.Unknown, false, null, null));
        p.Small.Should().Equal(new SmallCover("Handyversicherung Beispiel", 48m));
        p.PerYear.Should().Be(308m);
    }

    // Fahrplan: Ausgangspunkt ist jemand, bei dem alles stimmt.
    private static readonly BalanceView Fine = new(9_000m, 30_000m, 0m, 0m, 39_000m, [], []);
    private static readonly SavingView Saves = new(null, null, 3_000m, 0.2m, null, [], null, 1_000m, new(3_000m, 3_060m, 2_400m, 2_410m), 2);
    private static readonly OpenDebt Dear = new("Ratenkredit", 4_000m, 11m, 150m), Cheap = new("Hauskredit", 90_000m, 2m, 700m);
    private static ReserveState Reserve(decimal available) => new(available, 0m, available, available / 2_400m, 3, 7_200m, Math.Max(0m, 7_200m - available));
    private static GoalState Goal(bool? fits) => new(new(Guid.NewGuid(), "Reise", 1_000m, new(2027, 6, 1), 0m, Today, null), 0m, 1_000m, false, 200m, fits, null, false);
    private static BudgetView Budget(decimal? free = 600m, ReserveState? reserve = null, decimal fixedCosts = 1_000m, params GoalState[] goals) =>
        new(6, null, null, free is null ? new DateOnly(2027, 2, 1) : null, 3_000m, false, 3_000m, fixedCosts, 1_300m, 100m, 2_400m, free, 0m, 3, reserve ?? Reserve(7_500m), goals.Length > 0 ? goals : [Goal(true)]);

    private static CheckupView Look(BalanceView? balance = null, BudgetView? budget = null, SavingView? saving = null, IReadOnlyList<OpenDebt>? debts = null, double? inflation = 2) =>
        Checkup.Of(balance ?? Fine, budget ?? Budget(), saving ?? Saves, debts ?? [], inflation);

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
        var c = Look(Fine, Budget(600m, Reserve(1_000m), 2_000m, Goal(false)), Saves with { SavesAfter = 20 });
        State(c, CheckTopic.Safety).Should().Be((CheckState.Urgent, CheckReason.NoCushion));
        State(c, CheckTopic.Surplus).Should().Be((CheckState.Watch, CheckReason.HighFixed));
        State(c, CheckTopic.Routine).Should().Be((CheckState.Watch, CheckReason.SavesLate));
        c.Next.Should().Equal(CheckTopic.Safety, CheckTopic.Surplus, CheckTopic.Goals);
    }

    [Fact]
    public void Ruecklage_nennt_den_wichtigsten_Grund()
    {
        var c = Look(debts: [Dear, Cheap]).Checks.Single(x => x.Topic == CheckTopic.Safety);
        (c.State, c.Reason, c.Value, c.Name).Should().Be((CheckState.Urgent, CheckReason.DearDebt, 11m, "Ratenkredit"));
        State(Look(debts: [Cheap]), CheckTopic.Safety).Item1.Should().Be(CheckState.Good);
        State(Look(budget: Budget(reserve: Reserve(5_000m))), CheckTopic.Safety).Should().Be((CheckState.Watch, CheckReason.ReserveShort));
    }

    [Fact]
    public void Ueberschuss_und_Wachstum_werden_an_den_eigenen_Zahlen_gemessen()
    {
        State(Look(budget: Budget(-50m)), CheckTopic.Surplus).Should().Be((CheckState.Urgent, CheckReason.NothingLeft));
        State(Look(saving: Saves with { Percent = 30m }), CheckTopic.Surplus).Should().Be((CheckState.Watch, CheckReason.BelowAgreement));
        // Aus Gewohnheit 900 € zurückgelegt, im Schnitt bleiben 600 € übrig: kein verfehltes Ziel, aber das Ersparte schrumpft anderswo.
        Look(saving: Saves with { Eur = 900m, Automatic = true }).Checks.Single(x => x.Topic == CheckTopic.Surplus).Should().BeEquivalentTo(new { State = CheckState.Watch, Reason = CheckReason.FromSavings, Value = 600m, Target = 900m });
        State(Look(saving: Saves with { Eur = 620m, Automatic = true }), CheckTopic.Surplus).Should().Be((CheckState.Good, CheckReason.Fine));
        // Kein fester Prozentsatz: 5 % reichen, solange die Reserve steht; fehlt sie, zählt, wie lange es noch dauert.
        State(Look(saving: Saves with { Usual = 0.05m }), CheckTopic.Surplus).Should().Be((CheckState.Good, CheckReason.Fine));
        Look(Fine, Budget(100m, Reserve(2_500m)), Saves with { Usual = 0.05m }).Checks.Single(x => x.Topic == CheckTopic.Surplus).Should().BeEquivalentTo(new { State = CheckState.Watch, Reason = CheckReason.LowRate, Value = 0.05m, Target = 47m });
        State(Look(budget: Budget(fixedCosts: 2_000m)), CheckTopic.Surplus).Should().Be((CheckState.Good, CheckReason.Fine));
        State(Look(saving: Saves with { SavesAfter = null }), CheckTopic.Routine).Should().Be((CheckState.Watch, CheckReason.NoRoutine));
        State(Look(saving: Saves with { Drift = new(3_000m, 3_300m, 2_400m, 2_600m) }), CheckTopic.Growth).Should().Be((CheckState.Watch, CheckReason.Creep));
        State(Look(saving: Saves with { Drift = new(3_000m, 3_000m, 2_400m, 2_400m) }, inflation: 5), CheckTopic.Growth).Should().Be((CheckState.Watch, CheckReason.IncomeBehind));
        State(Look(saving: Saves with { Drift = new(3_000m, 3_000m, 2_400m, 2_400m) }, inflation: null), CheckTopic.Growth).Should().Be((CheckState.Good, CheckReason.Fine));
    }

    [Fact]
    public void Was_die_App_noch_nicht_weiss_bleibt_offen_statt_schlecht()
    {
        var c = Look(budget: Budget(null, new(5_000m, 0m, 5_000m, null, 3, null, null)), saving: Saves with { Drift = null, Usual = null, SavesAfter = null }, balance: new(0m, 0m, 0m, 0m, 0m, [], []));
        c.Checks.Where(x => x.Topic != CheckTopic.Goals).Should().OnlyContain(x => x.State == CheckState.Open);
        c.Checks[1].ReadyFrom.Should().Be(new DateOnly(2027, 2, 1));
        State(Look(budget: Budget() with { Goals = [] }), CheckTopic.Goals).Should().Be((CheckState.Open, CheckReason.NoGoals));
    }

    [Fact]
    public void Zur_Geldanlage_sagt_der_Finanzplan_nichts()
    {
        // Eine Empfehlung mit Bezug auf die Person wäre Anlageberatung (§ 2 Abs. 2 Nr. 4 WpIG). Auch wer fast alles in Aktien hat, bekommt dazu keinen Hinweis.
        Look(Fine with { Invested = 300_000m, Kinds = [new(MoneyKind.Stocks, 300_000m)] }, Budget(reserve: Reserve(90_000m))).Next.Should().BeEmpty();
        Enum.GetNames<CheckTopic>().Should().NotContain("Investing");
    }

    [Fact]
    public void Fruehere_Angaben_zu_Lebenslage_und_Risiko_fallen_beim_Lesen_weg()
    {
        const string old = """{"Life":{"Work":1,"Dependants":true},"Covers":{"Liability":true},"Risk":{"Horizon":3},"Level":4,"Crypto":0.1,"Reviewed":{"Month":"2026-12-03"}}""";
        var notes = System.Text.Json.JsonSerializer.Deserialize<AdviceNotes>(old)!;
        (notes.Covers![CoverKind.Liability], notes.Reviewed![ReviewSpan.Month]).Should().Be((true, new DateOnly(2026, 12, 3)));
        System.Text.Json.JsonSerializer.Serialize(notes).Should().NotContain("Life").And.NotContain("Risk").And.NotContain("Level").And.NotContain("Crypto");
    }
}
