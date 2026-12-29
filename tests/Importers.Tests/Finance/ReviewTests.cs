using KryptoSteuer.Application.Finance;
using KryptoSteuer.Application.Finance.Advice;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Importers.Tests.Finance;

/// <summary>Finanzberater: Prüftermine und Hinweise auf Veränderungen; alle Daten sind erfunden.</summary>
public class ReviewTests
{
    private static readonly DateOnly Today = new(2026, 12, 29);
    private static readonly IdeasView NoIdeas = new([], [], []);

    private static SavingMonth Month(int month, decimal income, decimal left, SavingLevel? level = null) => new(new(2026, month, 1), income, income - left, left, left / income, level is null ? null : 600m, level);
    private static SavingView Saving(params SavingMonth[] months) => new(null, HasLevel(months) ? 600m : null, 3_000m, 0.2m, null, months, null, 1_000m, null, 2);
    private static bool HasLevel(SavingMonth[] months) => months.Any(m => m.Level is not null);

    private static RegularPayment Contract(string name, decimal amount, PriceStep? step = null, Rhythm rhythm = Rhythm.Monthly) => new(name, name, PaymentCategory.Digital, rhythm, amount, true, 5, new(2026, 1, 1), Today, Today.AddDays(9), false, step);
    private static SpendingView View(params RegularPayment[] regular) => new([], [], Today, new DateOnly(2026, 1, 1), 0) { Regular = regular };

    private static GoalState Goal(string name, bool? fits) => new(new(Guid.NewGuid(), name, 1_000m, new(2027, 6, 1), 0m, Today, null), 0m, 1_000m, false, 200m, fits, null, false);
    private static BudgetView Budget(decimal months, params GoalState[] goals) => new(6, null, null, null, 3_000m, false, 3_000m, 1_000m, 1_300m, 100m, 2_400m, 600m, 0m, 3,
        new(months * 2_400m, 0m, months * 2_400m, months, 3, 7_200m, Math.Max(0m, 7_200m - months * 2_400m)), goals);
    private static ProtectionView Protected(CoverState state) => new(new(WorkKind.Employee, false, false, false), [new(CoverKind.Liability, CoverNeed.Must, state, true, null, null)], [], 0m, []);
    private static CheckupView Growing(CheckState state, CheckReason reason, decimal value, decimal? target = null) => new([new(CheckTopic.Growth, state, reason, value, target)], []);
    private static AllocationView Plan(MoneyKind? off) => new(10_000m, [new(MoneyKind.Stocks, 7_000m, 0.7m, 0.4m, 0m, 0m), new(MoneyKind.Cash, 3_000m, 0.3m, 0.6m, 0m, 100m)], false, 0m, 0m, 0m, 100m, Today, off, 12);
    private static WorthDay Day(DateOnly day, params (WealthClass Class, decimal Value)[] values) => new(day, values.ToDictionary(v => v.Class, v => v.Value));

    private static IReadOnlyList<Review> Look(SpendingView? view = null, BudgetView? budget = null, SavingView? saving = null, ProtectionView? protection = null, CheckupView? checkup = null, AllocationView? plan = null, WorthDay? now = null, IReadOnlyList<WorthDay>? days = null, AdviceNotes? notes = null) =>
        Reviews.Of(view ?? View(), budget ?? Budget(3m), saving, protection ?? Protected(CoverState.Has), checkup ?? Growing(CheckState.Open, CheckReason.NotKnown, 0m), MixLevel.Balanced, plan, now, days ?? [], notes ?? AdviceNotes.Empty, Today);

    [Fact]
    public void Prueft_selbst_was_sich_pruefen_laesst_und_fragt_den_Rest()
    {
        var r = Look(View(Contract("Strom", -90m, new(80m, 90m, new(2026, 11, 3))), Contract("Film", -13m, new(10m, 13m, new(2026, 10, 3))), Contract("Alt", -9m, new(8m, 9m, new(2026, 2, 3)))),
            Budget(2m, Goal("Reise", true), Goal("Auto", false)), Saving(Month(10, 3_000m, 700m, SavingLevel.Kept), Month(11, 3_000m, 300m, SavingLevel.Under)), Protected(CoverState.Missing), Growing(CheckState.Watch, CheckReason.IncomeBehind, 0m, 0.01m), Plan(MoneyKind.Stocks));
        r.Select(x => x.Span).Should().Equal(ReviewSpan.Month, ReviewSpan.Quarter, ReviewSpan.Year);
        r[0].Points.Should().Equal(new ReviewPoint(ReviewTopic.Saved, false, 300m, 600m, "2026-11-01"), new(ReviewTopic.Reserve, false, 2m, 3));
        r[1].Points.Should().Equal(new ReviewPoint(ReviewTopic.Goals, false, 1, 2, "Auto"), new(ReviewTopic.Raised, false, 156m, 2, "Strom"), new(ReviewTopic.Mix, false, 0.7m, 0.4m, "Stocks"));
        r[2].Points.Should().Equal(new ReviewPoint(ReviewTopic.Income, false, 0m, 0.01m), new(ReviewTopic.Life, false, 1), new(ReviewTopic.Level, null, Name: "Balanced"));
    }

    [Fact]
    public void Unbekanntes_fehlt_und_gilt_nie_als_bestanden()
    {
        var r = Look(budget: Budget(3m, Goal("Offen", null)));
        r[0].Points.Should().Equal(new ReviewPoint(ReviewTopic.Reserve, true, 3m, 3));
        r[1].Points.Should().Equal(new ReviewPoint(ReviewTopic.Raised, true, 0m, 0));
        r[2].Points.Should().Equal(new ReviewPoint(ReviewTopic.Life, null, 0), new(ReviewTopic.Level, null, Name: "Balanced"));
        r.Should().OnlyContain(x => x.Worth == null && x.Due && x.Next == null);
    }

    [Fact]
    public void Der_naechste_Termin_beginnt_am_Monatsersten()
    {
        var r = Look(notes: AdviceNotes.Empty with { Reviewed = new Dictionary<ReviewSpan, DateOnly> { [ReviewSpan.Month] = new(2026, 12, 3), [ReviewSpan.Quarter] = new(2026, 9, 30), [ReviewSpan.Year] = new(2026, 1, 31) } });
        r.Select(x => (x.Next, x.Due)).Should().Equal((new DateOnly(2027, 1, 1), false), (new DateOnly(2026, 12, 1), true), (new DateOnly(2027, 1, 1), false));
    }

    [Fact]
    public void Vergleicht_das_Vermoegen_mit_damals_und_nennt_was_neu_erfasst_ist()
    {
        var now = Day(Today, (WealthClass.Cash, 9_000m), (WealthClass.Crypto, 6_000m), (WealthClass.Debt, -4_000m));
        WorthDay[] days = [Day(new(2026, 1, 10), (WealthClass.Crypto, 5_000m)), Day(new(2026, 9, 25), (WealthClass.Crypto, 8_000m), (WealthClass.Debt, -5_000m)), Day(new(2026, 12, 28), (WealthClass.Crypto, 1m))];
        var saving = Saving(Month(9, 3_000m, 100m), Month(10, 3_000m, 200m), Month(11, 3_000m, 300m));
        var r = Look(saving: saving, now: now, days: days);
        r[0].Worth.Should().BeNull();
        r[1].Worth.Should().BeEquivalentTo(new WorthChange(new(2026, 9, 25), 3_000m, 11_000m, 600m, [WealthClass.Cash]));
        // Ein Jahr zurück liegt der nächste Tag zwölf Tage daneben; von den Monaten sind nur drei bekannt.
        r[2].Worth.Should().BeEquivalentTo(new WorthChange(new(2026, 1, 10), 5_000m, 11_000m, null, [WealthClass.Cash, WealthClass.Debt]));
        Look(saving: saving, now: null, days: days)[1].Worth.Should().BeNull();
        Look(now: now, days: [Day(new(2026, 8, 1), (WealthClass.Crypto, 1m))])[1].Worth.Should().BeNull();
    }

    private static IReadOnlyList<Hint> Hinted(SavingView? saving, DateOnly? next = null) => Hints.Of(View() with { Saving = saving }, Budget(3m), NoIdeas, Today, next).Hints;

    [Fact]
    public void Meldet_wenn_viel_weniger_hereinkam_oder_die_Sparrate_zweimal_verfehlt_ist()
    {
        Hinted(Saving(Month(8, 3_000m, 600m), Month(9, 3_000m, 600m), Month(10, 3_100m, 600m), Month(11, 1_800m, -200m))).Should().Equal(new Hint("income:2026-11", HintKind.IncomeLow, null, 1_200m, new(2026, 11, 1)));
        Hinted(Saving(Month(8, 3_000m, 600m), Month(9, 3_000m, 600m), Month(10, 3_100m, 600m), Month(11, 2_400m, 0m))).Should().BeEmpty();
        // Ohne drei Monate davor gibt es kein „sonst“.
        Hinted(Saving(Month(10, 3_000m, 600m), Month(11, 1_000m, 0m))).Should().BeEmpty();
        Hinted(Saving(Month(10, 3_000m, 100m, SavingLevel.Missed), Month(11, 3_000m, 300m, SavingLevel.Under))).Should().Equal(new Hint("slip:2026-11", HintKind.Slipping, null, 400m, new(2026, 11, 1)));
        Hinted(Saving(Month(10, 3_000m, 500m, SavingLevel.Close), Month(11, 3_000m, 100m, SavingLevel.Missed))).Should().BeEmpty();
    }

    [Fact]
    public void Erinnert_nur_wer_schon_einmal_nachgesehen_hat()
    {
        Hinted(null).Should().BeEmpty();
        Hinted(null, new(2027, 1, 1)).Should().BeEmpty();
        Hinted(null, new(2026, 12, 1)).Should().Equal(new Hint("review:2026-12", HintKind.ReviewDue, null, null, new(2026, 12, 1)));
    }
}
