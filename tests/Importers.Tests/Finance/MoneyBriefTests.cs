using KryptoSteuer.Application.Ai;
using KryptoSteuer.Application.Finance;
using KryptoSteuer.Application.Finance.Advice;
using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;
using C = KryptoSteuer.Application.Finance.PaymentCategory;

namespace KryptoSteuer.Importers.Tests.Finance;

/// <summary>Was eine KI von den eigenen Finanzen sehen darf. Alle Daten sind erfunden.</summary>
public class MoneyBriefTests
{
    private static readonly DateOnly Today = new(2026, 12, 29);
    /// <summary>Steht in jedem Namen, der die App nicht verlassen darf.</summary>
    private const string Secret = "Geheim";

    private static SpendingMonth Month(int month, decimal health = 137m) =>
        new(new(2026, month, 1), new Dictionary<C, decimal> { [C.Housing] = 912m, [C.Groceries] = month == 11 ? 555m : 343m, [C.Health] = health, [C.Government] = 41m, [C.Unknown] = 22m }, 2_345.67m);

    private static MoneyFacts Facts(int from = 5, WealthGroup[]? groups = null)
    {
        RegularPayment Contract(string id, C category, decimal amount, Rhythm rhythm = Rhythm.Monthly, bool ended = false) => new(id, Secret + id, category, rhythm, amount, true, 6, new(2026, 1, 1), new(2026, 12, 1), new(2027, 1, 1), ended, null);
        var spending = new SpendingView([.. Enumerable.Range(from, 13 - from).Select(m => Month(m))], [new("p1", Guid.NewGuid(), new(2026, 11, 3), -54.32m, Secret + "laden", Secret + "zweck", C.Groceries, CategoryBasis.Name, 1, null)], Today, new DateOnly(2026, 1, 1), 0)
        {
            Regular = [Contract("Miete", C.Housing, -912m), Contract("Praxis", C.Health, -40m), Contract("Haftpflicht", C.Insurance, -118m, Rhythm.Yearly), Contract("Alt", C.Insurance, -500m, ended: true), Contract("Weg", C.Digital, -77m), Contract("Depot", C.Moved, -150m)],
            Dismissed = ["regular:Weg"],
        };
        var goal = new SavingsGoal(Guid.NewGuid(), Secret + "reise", 1_987m, new(2027, 8, 1), 310m, Today, null);
        var plan = new BudgetView(7, new(2026, 5, 1), new(2026, 11, 1), null, 2_345.67m, false, 2_345.67m, 961.83m, 512.4m, 63m, 1_537m, 808m, 150m, 3, new(4_321m, 310m, 4_011m, 2.61m, 3, 4_611m, 600m), [new(goal, 310m, 1_677m, false, 210m, true, null, false), new(goal, 1_987m, 0m, true, null, null, null, false)])
        {
            Steps = [new(MoneyStepKind.Debt, Secret + "kredit", 3_456m, 100m, Today, null, Rate: 7.9m)],
            Outlook = new(Today, 4_321m, [new(new(2027, 1, 31), 4_500m, 3_900m, 5_000m, 0m), new(new(2027, 3, 31), 1_234m, -432m, 2_000m, 900m), new(new(2027, 12, 31), 9_876m, 6_000m, 13_000m, 0m)], null),
        };
        var ideas = new IdeasView([new("a", IdeaKind.Subscription, Secret + "abo", 155.88m, 155.88m), new("b", IdeaKind.Subscription, Secret + "abo2", 60m, 60m), new("c", IdeaKind.TradingFees, Secret + "börse", 444m, null), new("d", IdeaKind.LossSale, null, 1_500m, null),
            // Gewohnheiten nennt die Einwilligung nicht; sie bleiben auf dem Rechner.
            new("f", IdeaKind.Habit, Secret + "tabak", 777m, 777m), new("g", IdeaKind.OwnHabit, Secret + "eigen", 777m, 777m), new("h", IdeaKind.Rise, null, 777m, 777m) { Category = C.EatingOut }, new("i", IdeaKind.Cheaper, null, 777m, 777m) { Category = C.EatingOut }], [], [new("e", IdeaKind.BankFees, null, 99m, null)]);
        return new(spending, plan, ideas, new WealthView(default, 0m, groups ?? [], [], []), Today);
    }

    [Fact]
    public void Nur_gerundete_Summen_und_nie_ein_Name()
    {
        var text = MoneyBrief.Write(Facts(), wealth: false);
        text.Should().NotContain(Secret).And.NotContain("54").And.NotContain("2.345").And.NotContain("4.321").And.NotContain("p1");
        text.Should().Contain("Stand: Dezember 2026.").And.Contain("- Einkommen: 2.300 € (gemessen)").And.Contain("- Verträge und feste Kosten: 960 €").And.Contain("- Es bleibt frei: 810 €");
        text.Should().Contain("dahinter im November 2026").And.Contain("- Lebensmittel: 380 €, 560 €");
        text.Should().Contain("- Wohnen und Garten: 1, zusammen 11.000 € im Jahr").And.Contain("- Versicherungen: 1, zusammen 120 € im Jahr");
        text.Should().Contain("- Ziel 1: 2.000 €, davon da: 310 €, bis August 2027, nötig im Monat: 210 €, passt").And.NotContain("Ziel 2");
        text.Should().Contain("- Kredit 1: noch 3.500 € zu 7,9 % Zins").And.Contain("- Tiefster Stand: 1.200 € Ende März 2027, bei schlechtem Verlauf -430 €");
        text.Should().Contain("- Abos, auf die man verzichten könnte: 2, zusammen 220 € im Jahr").And.NotContain("Gebühren der Bank", "Ausgeblendetes bleibt draußen").And.NotContain("780");
    }

    [Fact]
    public void Gesundheit_Aemter_und_Unklares_stehen_nur_zusammengefasst()
    {
        var text = MoneyBrief.Write(Facts(), wealth: true);
        text.Should().NotContain("Gesundheit").And.NotContain("Ämter").And.NotContain("137").And.NotContain("140 €");
        text.Should().Contain("- Übriges: 200 €, 200 €").And.Contain("- Übriges: 1, zusammen 480 € im Jahr");
    }

    [Fact]
    public void Vermoegen_Boersen_und_Steuer_nur_mit_eigener_Zustimmung()
    {
        WealthPosition Position(string name) => new(WealthClass.Crypto, name, null, null, null, 1m, null, null, null, null, WealthBasis.Bookings);
        var facts = Facts(groups: [new(WealthClass.Crypto, 17_598m, [Position(Secret + "coin")], []), new(WealthClass.Securities, 2_011m, [Position(Secret + "fonds"), Position("x")], [Secret + "ohne"]), new(WealthClass.Metals, 0m, [], []), new(WealthClass.Other, 0m, [Position("y")], ["y"])]);
        MoneyBrief.Write(facts, wealth: false).Should().NotContain("Kryptowerte").And.NotContain("Handelsgebühren").And.NotContain("Verkäufen");
        var text = MoneyBrief.Write(facts, wealth: true);
        text.Should().Contain("- Kryptowerte: 18.000 €\n").And.Contain("- Aktien und Fonds: 2.000 €, nicht alles davon hat einen bekannten Wert").And.Contain("- Handelsgebühren an Börsen: 440 € im letzten Jahr").And.Contain("Verkäufen in diesem Jahr: 1.500 €");
        text.Should().NotContain(Secret).And.NotContain("Edelmetalle").And.Contain("- Sonstiger Besitz: unbekannt");
    }

    [Fact]
    public void Stufe_und_Aufteilung_nur_in_Prozent_und_nur_mit_eigener_Zustimmung()
    {
        var allocation = new AllocationView(7_654m, [new(MoneyKind.Cash, 4_567m, 0.5967m, 0.4m, 0m, 0m), new(MoneyKind.Stocks, 3_087m, 0.4033m, 0.6m, 0m, 187m)], false, 0m, 0m, 0m, 187m, Today, MoneyKind.Cash, 12);
        var facts = Facts() with { Level = MixLevel.Balanced, Allocation = allocation };
        MoneyBrief.Write(facts, wealth: false).Should().NotContain("Stufe").And.NotContain("60 %");
        MoneyBrief.Write(facts, wealth: true).Should().EndWith("\nAnlegen, gewählte Stufe „Ausgewogen“: Anteil heute, dahinter Ziel, ohne die Reserve\n- Tagesgeld: 60 %, 40 %\n- Aktien: 40 %, 60 %\n- Im Monat dafür übrig: 190 €\n").And.NotContain("7.6").And.NotContain("4.5");
        MoneyBrief.Write(facts with { Allocation = null }, wealth: true).Should().EndWith("\nAnlegen, gewählte Stufe „Ausgewogen“\n");
        MoneyBrief.Write(Facts(), wealth: true).Should().NotContain("Stufe");
    }

    [Fact]
    public void Unbekanntes_heisst_unbekannt_und_nie_null_Euro()
    {
        var facts = Facts(from: 11);
        var text = MoneyBrief.Write(facts with { Plan = facts.Plan with { Months = 1, Income = null, Fixed = null, Everyday = null, Rare = null, Free = null, Reserve = null, Goals = [], Steps = [], Outlook = null } }, wealth: false);
        text.Should().Contain("- Einkommen: unbekannt\n").And.Contain("- Es bleibt frei: unbekannt").And.Contain("erst ein voller Monat, nötig sind 3").And.NotContain("Ausgaben je Monat");
    }

    [Theory]
    [InlineData(2_345.67, 2_300)]
    [InlineData(-19_609, -20_000)]
    [InlineData(999, 1_000)]
    [InlineData(43, 40)]
    [InlineData(7, 10)]
    [InlineData(1_234_567, 1_200_000)]
    public void Rundet_auf_zwei_Stellen(double exact, double rounded) => MoneyBrief.Rounded((decimal)exact).Should().Be((decimal)rounded);

    [Theory]
    [InlineData("Kann ich mir ein Auto für 12.000 € leisten?", null)]
    [InlineData("Reicht das bis 2045, wenn ich 250 im Monat spare und 10 000 da sind?", null)]
    [InlineData(" ", "Bitte stelle")]
    [InlineData("Was ist mit DE89 3704 0044 0532 0130 00?", "Kontonummer")]
    [InlineData("Was ist mit de89370400440532013000 los", "Kontonummer")]
    [InlineData("Karte 4111 1111 1111 1111 sperren?", "Kontonummer")]
    [InlineData("Schreib an max@example.org bitte", "E-Mail")]
    [InlineData("Schlüssel e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855 ok?", "geheimer Schlüssel")]
    public void Haelt_auf_was_nicht_in_eine_Frage_gehoert(string question, string? reason)
    {
        var said = MoneyBrief.Reject(question);
        if (reason is null) said.Should().BeNull();
        else said.Should().Contain(reason == "Kontonummer" ? "Konto- oder Kartennummer" : reason);
    }

    [Fact]
    public void Zu_lange_Fragen_gehen_nicht() => MoneyBrief.Reject(new string('a', MoneyBrief.LongestQuestion + 1)).Should().Contain("höchstens 500 Zeichen");

    private static AiReply Reply(string json) => new(json, "m", new(1, 1, 0), 0.02m, [], []);

    [Fact]
    public void Liest_die_Antwort_und_kuerzt_Uebergrosses()
    {
        var (answer, steps, missing) = MoneyPrompt.Read(Reply("""{"answer":" Ja. ","steps":["a",""," b ","c","d","e","f"],"missing":" "}"""));
        (answer, missing).Should().Be(("Ja.", null));
        steps.Should().Equal("a", "b", "c", "d", "e");
        foreach (var bad in new[] { "kein json", "{}", """{"answer":"","steps":[],"missing":""}""", """{"answer":"x","steps":5,"missing":""}""" })
            FluentActions.Invoking(() => MoneyPrompt.Read(Reply(bad))).Should().Throw<AiException>().Which.CostUsd.Should().Be(0.02m);
    }

    [Fact]
    public void Nennt_Betraege_die_nicht_aus_den_Daten_stammen()
    {
        const string known = "- Es bleibt frei: 810 €\n- Einkommen: 2.300 €\nFrage: Reichen 12000 Euro?";
        MoneyPrompt.Unproven(["Dir bleiben 810 € von 2300 Euro. In 12 Monaten sind das 9.720 €, also 9720 €.", "Für 12.000 € fehlen 2.280,50 EUR."], known).Should().Equal("9.720 €", "2.280,50 €");
        MoneyPrompt.Unproven(["In 15 Monaten."], known).Should().BeEmpty();
    }

    [Fact]
    public void Kennzeichen_aendert_sich_mit_jedem_Teil()
    {
        MoneyBrief.Mark("a", "b").Should().Be(MoneyBrief.Mark("a", "b")).And.NotBe(MoneyBrief.Mark("ab", "")).And.NotBe(MoneyBrief.Mark("a", "c"));
    }
}
