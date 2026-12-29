using KryptoSteuer.Application.Finance;
using C = KryptoSteuer.Application.Finance.PaymentCategory;

namespace KryptoSteuer.Importers.Tests.Finance;

/// <summary>Die drei wichtigsten Hinweise; alle Daten sind erfunden.</summary>
public class HintsTests
{
    private static readonly DateOnly Today = new(2026, 12, 29);

    private static RegularPayment Contract(string name, decimal amount, Rhythm rhythm, DateOnly next, PriceStep? step = null, bool ended = false, C category = C.Insurance) =>
        new(name, name, category, rhythm, amount, true, 5, new(2025, 1, 1), next.AddMonths(-1), next, ended, step);

    private static SpendingView View(params RegularPayment[] regular) => new([], [], Today, new DateOnly(2026, 1, 1), 0) { Regular = regular };

    private static BudgetView Plan(params (decimal Expected, decimal Low)[] months) => new(6, null, null, null, 2_000m, false, 2_000m, 1_000m, 500m, 0m, 1_500m, 500m, 0m, 3, null, [])
    {
        Outlook = months.Length == 0 ? null : new(Today, 1_000m, [.. months.Select((m, i) => new LiquidityMonth(new DateOnly(2027, 1, 1).AddMonths(i).AddDays(-1), m.Expected, m.Low, m.Expected, 0m))], null),
    };

    private static IdeasView Found(params Idea[] open) => new(open, [], []);

    private static readonly Idea Fees = new("idea:fees:x", IdeaKind.TradingFees, "Börse", 90m, null), Loss = new("idea:loss:2026", IdeaKind.LossSale, null, 1_500m, null) { Year = 2026 };

    [Fact]
    public void Hoechstens_drei_und_das_Dringende_zuerst()
    {
        var view = View(Contract("Kfz", -412m, Rhythm.Yearly, new(2027, 1, 4)), Contract("Film", -12.99m, Rhythm.Monthly, new(2027, 1, 3), new(9.99m, 12.99m, new(2026, 12, 3)))) with { Doubles = [new("a+b", "Möbel", -89m, new(2026, 12, 3), new(2026, 12, 4))] };
        var hints = Hints.Of(view, Plan((1_000m, 900m), (200m, -50m)), Found(Loss, Fees), Today).Hints;
        hints.Select(h => h.Kind).Should().Equal(HintKind.Shortfall, HintKind.Double, HintKind.Idea);
        hints.Select(h => h.Id).Should().Equal("short:2027-01", "double:a+b", "idea:loss:2026");
        hints[1].Amount.Should().Be(89m);
        hints[2].Idea.Should().Be(Loss);
        // Ausgeblendetes macht Platz; vom Rest kommt zuerst, was einen Termin hat.
        var after = Hints.Of(view with { Dismissed = ["short:2027-01", "double:a+b", "idea:loss:2026"] }, Plan((1_000m, 900m), (200m, -50m)), Found(Fees), Today).Hints;
        after.Select(h => (h.Id, h.Amount)).Should().Equal(("due:Kfz:2027-01-04", 412m), ("raised:Film:2026-12-03", 36m), ("idea:fees:x", 90m));
    }

    [Fact]
    public void Nennt_die_Sparrate_erst_wenn_eine_vereinbart_ist()
    {
        SavingView Saving(SavingLevel? level) => new(20m, null, 2_000m, 0.2m, 1_600m, [], new(Today, 0m, 0m, 0m, new(new(2026, 12, 1), 2_000m, 1_700m, 300m, 0.15m, level is null ? null : 400m, level), null, 3, 0m, null), null, null, null);
        Hints.Of(View() with { Saving = Saving(SavingLevel.Close) }, Plan(), Found(), Today).Saving!.Rate.Should().Be(0.15m);
        Hints.Of(View() with { Saving = Saving(null) }, Plan(), Found(), Today).Saving.Should().BeNull();
    }

    [Fact]
    public void Knappes_Guthaben_nur_wenn_es_absehbar_ist()
    {
        Hint? Short(params (decimal, decimal)[] months) => Hints.Of(View(), Plan(months), Found(), Today).Hints.SingleOrDefault();
        // Wahrscheinlich: wann auch immer. Nur möglich: höchstens drei Monate voraus.
        Short((900m, 800m), (500m, 100m), (100m, -90m), (-10m, -200m)).Should().BeEquivalentTo(new { Day = new DateOnly(2027, 2, 28), Likely = false });
        Short((900m, 800m), (500m, 400m), (400m, 300m), (300m, 200m), (200m, 100m), (-30m, -100m)).Should().BeEquivalentTo(new { Day = new DateOnly(2027, 5, 31), Likely = true, Amount = 30m });
        Short((900m, 800m), (500m, 400m), (400m, 300m), (300m, 200m), (200m, -100m)).Should().BeNull();
        Short().Should().BeNull();
    }

    [Fact]
    public void Abbuchungen_nur_wenn_sie_selten_gross_und_nah_sind()
    {
        var view = View(Contract("Miete", -850m, Rhythm.Monthly, new(2027, 1, 1)), Contract("Klein", -40m, Rhythm.Yearly, new(2027, 1, 5)), Contract("Fern", -300m, Rhythm.Yearly, new(2027, 3, 5)), Contract("Vorbei", -300m, Rhythm.Yearly, new(2027, 1, 5), ended: true),
            Contract("Depot", -500m, Rhythm.Quarterly, new(2027, 1, 5), category: C.Moved), Contract("Weg", -300m, Rhythm.Yearly, new(2027, 1, 5)), Contract("Billiger", -10m, Rhythm.Monthly, new(2027, 1, 5), new(12m, 10m, new(2026, 12, 3))), Contract("Alt", -12m, Rhythm.Monthly, new(2027, 1, 5), new(10m, 12m, new(2026, 6, 3))));
        Hints.Of(view with { Dismissed = ["regular:Weg"] }, Plan(), Found(), Today).Hints.Should().BeEmpty();
    }

    [Fact]
    public void Ein_Ziel_das_nicht_reicht_steht_vor_gewoehnlichen_Vorschlaegen_und_blosses_Vergleichen_draengt_sich_nicht_auf()
    {
        var goal = new SavingsGoal(Guid.NewGuid(), "Auto", 9_000m, new DateOnly(2027, 8, 1), 0m, Today, null);
        var plan = Plan() with { Goals = [new(goal, 0m, 9_000m, false, 1_125m, false, null, false), new(goal with { Id = Guid.NewGuid() }, 0m, 10m, false, 10m, true, null, false)] };
        var hints = Hints.Of(View(), plan, Found(Fees, new Idea("idea:contract:Strom", IdeaKind.Compare, "Strom", 900m, null)), Today).Hints;
        hints.Select(h => (h.Id, h.Name)).Should().Equal(($"goal:{goal.Id}:2027-08-01", "Auto"), ("idea:fees:x", "Börse"));
    }

    [Fact]
    public void Ohne_Bank_bleiben_Hinweise_aus_Buchungen_aber_kein_freies_Geld()
    {
        var none = Hints.Of(null, null, Found(Fees), Today);
        (none.Bank, none.Free, none.Last).Should().Be((false, null, null));
        none.Hints.Should().ContainSingle();
        Hints.Of(View() with { BankSince = null }, null, Found(), Today).Bank.Should().BeFalse();
    }

    [Fact]
    public void Nennt_was_im_letzten_vollen_Monat_uebrig_blieb()
    {
        var giro = Guid.NewGuid();
        var payments = Enumerable.Range(0, 4).SelectMany(i => new[] { new Payment($"i{i}", giro, new(2026, 9 + i, 2), 2_000m) { Merchant = "Beispiel GmbH" }, new Payment($"o{i}", giro, new(2026, 9 + i, 5), -300m - i) { Merchant = "REWE" } }).ToList();
        var view = Spending.Build(payments, CategoryRules.Empty, Today, new DateOnly(2026, 9, 2), 0, Today)!;
        var hints = Hints.Of(view, Plan(), Found(), Today);
        (hints.Bank, hints.Free, hints.Last).Should().Be((true, 500m, new MonthResult(new(2026, 11, 1), 1_698m)));
    }
}
