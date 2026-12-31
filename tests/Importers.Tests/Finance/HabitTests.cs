using KryptoSteuer.Application.Finance;
using C = KryptoSteuer.Application.Finance.PaymentCategory;

namespace KryptoSteuer.Importers.Tests.Finance;

/// <summary>Gewohnheiten und Kategorien, bei denen etwas zu holen ist; alle Daten sind erfunden.</summary>
public class HabitTests
{
    private static readonly Guid Giro = Guid.NewGuid();
    private static readonly DateOnly Today = new(2026, 12, 11);
    private int _ids;

    private Payment Card(string name, decimal amount, DateOnly day, string? code = null) => new($"p{_ids++}", Giro, day, amount) { Merchant = name, Code = code, Card = true };

    /// <summary>Von Januar bis November je Monat; der Januar ist angebrochen.</summary>
    private List<Payment> Each(Func<int, IEnumerable<Payment>> of) => [.. Enumerable.Range(1, 11).SelectMany(of)];

    private static IdeaInput Input(IReadOnlyList<Payment> payments) => new(Today) { Spending = Spending.Build(payments, CategoryRules.Empty, Today.AddDays(-1), null, 0, Today) };

    [Theory]
    [InlineData("Tabak & Lotto Muster", null, "tobacco")]
    [InlineData("Muster Shop", "5993", "tobacco")]
    [InlineData("LIEFERANDO.DE", "5814", "delivery")]
    [InlineData("Uber Eats", null, "delivery")]
    [InlineData("UBER TRIP", null, "taxi")]
    [InlineData("Lotto24 AG", null, "gambling")]
    [InlineData("REWE", "5411", null)]
    [InlineData("Lottermann Bau", null, null)]
    public void Erkennt_Gewohnheiten_am_Laden(string name, string? code, string? key) => Habits.Of(Card(name, -5m, Today, code))?.Key.Should().Be(key);

    [Fact]
    public void Gewohnheiten_stehen_mit_ihren_Kosten_im_Jahr()
    {
        var idea = Ideas.Find(Input(Each(m => [Card("Tabak Muster", -8m, new(2026, m, 3)), Card("Tabak Muster", -9m, new(2026, m, 9)), Card("Vape Muster", -13m, new(2026, m, 25))]))).Open.Should().ContainSingle().Subject;
        (idea.Id, idea.Kind, idea.Name, idea.Amount, idea.Gain, idea.Count).Should().Be(("idea:habit:tobacco", IdeaKind.Habit, "Zigaretten und Tabak", 360m, 360m, 3));
    }

    [Fact]
    public void Einzelnes_und_Kleines_ist_keine_Gewohnheit()
    {
        Ideas.Find(Input([.. Each(m => [Card("REWE", -50m, new(2026, m, 5 + m))]), Card("Lotto24", -200m, new(2026, 6, 3))])).Open.Should().BeEmpty();
        Ideas.Find(Input(Each(m => [Card("Lotto24", -4m, new(2026, m, 3 + m)), Card("Lotto24", -3m, new(2026, m, 20))]))).Open.Should().BeEmpty();
    }

    [Fact]
    public void Eine_Kategorie_die_dauerhaft_teurer_wurde()
    {
        var idea = Ideas.Find(Input(Each(m => [Card("Gasthaus Muster", m >= 9 ? -160m : -100m, new(2026, m, m % 2 == 0 ? 5 : 20), "5812")]))).Open.Should().ContainSingle().Subject;
        (idea.Id, idea.Kind, idea.Category, idea.Amount, idea.Gain).Should().Be(("idea:category:EatingOut", IdeaKind.Rise, C.EatingOut, 1_920m, 720m));
        var proof = idea.Proof!;
        proof.Months.Where(m => m.Marked).Select(m => (m.Month.Month, m.Spent)).Should().Equal((9, 160m), (10, 160m), (11, 160m));
        proof.Shops.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Name = "Gasthaus Muster", Now = 160m, Before = 100m, Count = 3 });
        // Ein einzelner teurer Monat ist kein Anstieg.
        Ideas.Find(Input(Each(m => [Card("Gasthaus Muster", m == 11 ? -400m : -100m, new(2026, m, m % 2 == 0 ? 5 : 20), "5812")]))).Open.Should().BeEmpty();
    }

    [Fact]
    public void Ein_Anstieg_nennt_die_Laeden_und_Tage_die_ihn_ausmachen()
    {
        var idea = Ideas.Find(Input(Each(m => [Card("Kino Muster", -40m, new(2026, m, m % 2 == 0 ? 5 : 20), "7832"), .. m >= 9 ? new[] { Card("Therme Beispiel", -50m, new(2026, m, 12), "7832"), Card("Therme Beispiel", -30m, new(2026, m, 26), "7832") } : [Card("Kegelbahn Beispiel", -10m, new(2026, m, m % 2 == 0 ? 22 : 8), "7832")]]))).Open.Should().ContainSingle().Subject;
        idea.Kind.Should().Be(IdeaKind.Rise);
        // Das Kino kostet dasselbe, die Kegelbahn fiel weg: Beides erklärt den Anstieg nicht.
        var shop = idea.Proof!.Shops.Should().ContainSingle().Subject;
        (shop.Name, shop.Now, shop.Before, shop.Count).Should().Be(("Therme Beispiel", 80m, 0m, 6));
        shop.Payments.Take(2).Should().Equal(new ProofPayment(new(2026, 11, 26), 30m), new ProofPayment(new(2026, 11, 12), 50m));
    }

    [Fact]
    public void Eine_Gewohnheit_nennt_ihre_Laeden_ohne_Vergleich()
    {
        var proof = Ideas.Find(Input(Each(m => [Card("Tabak Muster", -20m, new(2026, m, 3)), Card("Vape Muster", -10m, new(2026, m, 25))]))).Open.Should().ContainSingle().Subject.Proof!;
        proof.Shops.Select(s => (s.Name, s.Now, s.Before)).Should().Equal(("Tabak Muster", 20m, null), ("Vape Muster", 10m, null));
        proof.Months.Should().OnlyContain(m => m.Spent == 30m && !m.Marked);
    }

    [Fact]
    public void Die_eigenen_guenstigen_Monate_zeigen_was_geht_und_draengen_sich_nicht_auf()
    {
        var view = Input(Each(m => [Card("Markt Muster", m % 3 == 0 ? -300m : -400m, new(2026, m, m % 2 == 0 ? 5 : 20), "5411")]));
        var found = Ideas.Find(view);
        var idea = found.Open.Should().ContainSingle().Subject;
        (idea.Kind, idea.Category, idea.Amount, idea.Gain).Should().Be((IdeaKind.Cheaper, C.Groceries, 4_800m, 1_200m));
        idea.Proof!.Months.Where(m => m.Marked).Select(m => m.Month.Month).Should().Equal(3, 6, 9);
        idea.Proof.Shops.Single().Should().BeEquivalentTo(new { Now = 400m, Before = 300m });
        Hints.Of(view.Spending, null, found, Today).Hints.Should().BeEmpty();
    }

    [Fact]
    public void Kein_Euro_steht_in_zwei_Vorschlaegen()
    {
        // Fast Food zählt als Gewohnheit und nicht noch einmal bei „Essen gehen“.
        var ideas = Ideas.Find(Input(Each(m => [Card("Burger King", m >= 9 ? -80m : -30m, new(2026, m, m % 2 == 0 ? 5 : 20), "5814")]))).Open;
        ideas.Select(i => i.Kind).Should().Equal(IdeaKind.Habit);
    }

    [Fact]
    public void Eigene_Angaben_gelten_ohne_Zahlung_und_sind_nicht_messbar()
    {
        var own = new OwnHabit(Guid.NewGuid(), "Zigaretten im Supermarkt", 120m);
        var input = new IdeaInput(Today) { Habits = [own] };
        var idea = Ideas.Find(input).Open.Should().ContainSingle().Subject;
        (idea.Id, idea.Kind, idea.Name, idea.Amount).Should().Be(($"idea:own:{own.Id:N}", IdeaKind.OwnHabit, own.Name, 1_440m));
        Ideas.Find(input with { Accepted = new Dictionary<string, AcceptedIdea> { [idea.Id] = Ideas.Accept(idea, Today) } }).Accepted.Single().Outcome.Should().Be(IdeaOutcome.Done);
    }

    [Fact]
    public void Nach_drei_Monaten_zeigt_sich_ob_es_weniger_wurde()
    {
        var payments = Each(m => [Card("Tabak Muster", m > 8 ? -10m : -40m, new(2026, m, 3)), Card("Gasthaus Muster", -100m, new(2026, m, m % 2 == 0 ? 5 : 20), "5812")]);
        AcceptedState State(string id, IdeaKind kind, decimal perYear, DateOnly on) => Ideas.Find(Input(payments) with { Accepted = new Dictionary<string, AcceptedIdea> { [id] = new(kind, "x", on, perYear) } }).Accepted.Single();
        // 101 Tage im alten Tempo wären 132,82 €, bezahlt sind drei mal 10 €.
        var less = State("idea:habit:tobacco", IdeaKind.Habit, 480m, new(2026, 8, 31));
        less.Outcome.Should().Be(IdeaOutcome.Saved);
        less.Saved.Should().BeApproximately(480m * 101 / 365 - 30m, 0.01m);
        State("idea:habit:tobacco", IdeaKind.Habit, 480m, new(2026, 11, 1)).Outcome.Should().Be(IdeaOutcome.TooEarly);
        var same = State("idea:category:EatingOut", IdeaKind.Rise, 1_000m, new(2026, 8, 31));
        (same.Outcome, same.Category).Should().Be((IdeaOutcome.Unchanged, C.EatingOut));
    }
}
