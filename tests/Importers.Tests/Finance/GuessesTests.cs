using KryptoSteuer.Application.Finance;
using C = KryptoSteuer.Application.Finance.PaymentCategory;

namespace KryptoSteuer.Importers.Tests.Finance;

/// <summary>Was die App selbst einschätzt, wonach sie fragt, und geliehenes Geld (#175). Alles erfunden.</summary>
public class GuessesTests
{
    private static readonly DateOnly Today = new(2026, 12, 30);
    private static readonly Guid Bank = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static Payment Pay(string id, DateOnly day, decimal amount, string? name, string? purpose = null, bool card = false) => new(id, Bank, day, amount) { Merchant = name, Purpose = purpose, Card = card };

    /// <summary>Gehalt von 2.500 € im Monat, dem Bezugswert des Maßstabs.</summary>
    private static IEnumerable<Payment> Wages() => Enumerable.Range(0, 12).Select(i => Pay($"gehalt{i}", new DateOnly(2026, 12, 1).AddMonths(-i), 2500m, "Arbeitgeber Beispiel GmbH", "Gehalt"));

    private static SpendingView View(params Payment[] payments) => View(CategoryRules.Empty, payments);

    private static SpendingView View(CategoryRules rules, params Payment[] payments) => Spending.Build([.. Wages(), .. payments], rules, Today, new(2025, 12, 1), 0, Today)!;

    private static (C Category, CategoryBasis Basis) Of(SpendingView view, string id) => view.Payments.Where(p => p.Id == id).Select(p => (p.Category, p.Basis)).Single();

    [Theory]
    [InlineData("PayPal Europe S.a.r.l. et Cie S.C.A", "1234/PP.8901.PP/. , Ihr Einkauf bei", false, 40, C.Shopping)]
    [InlineData("PayPal Europe S.a.r.l. et Cie S.C.A", "1234/PP.8901.PP/. , Ihr Einkauf bei", false, 900, C.Shopping)]
    [InlineData("Anna Beispiel", "Pizza gestern", false, 18, C.EatingOut)]
    [InlineData("Anna Beispiel", "Urlaub Anteil", false, 700, C.Travel)]
    [InlineData("Anna Beispiel", "Netflix Anteil", false, 6, C.Digital)]
    [InlineData("Anna Beispiel", "Danke", false, 20, C.Other)]
    [InlineData("Muster Handels GmbH//Musterstadt/DE", "2026-03-07T10:02 Debitk.2 2029-12", false, 45, C.Shopping)]
    [InlineData("Heimatfreunde Musterstadt e.V.", "Beitrag 2026", false, 30, C.Leisure)]
    [InlineData("Muster GmbH", "Rechnung 77", false, 60, C.Other)]
    public void Kleines_und_Offensichtliches_schaetzt_die_App_selbst_ein(string name, string purpose, bool card, int amount, C category) =>
        Of(View(Pay("p", new(2026, 11, 5), -amount, name, purpose, card)), "p").Should().Be((category, CategoryBasis.Likely));

    [Theory]
    [InlineData("Anna Beispiel", "Danke", 400)]
    [InlineData("Muster GmbH", "Rechnung 77", 800)]
    [InlineData("Muster Handels GmbH//Musterstadt/DE", "2026-11-05T10:02 Debitk.2 2029-12", 1200)]
    public void Nur_viel_Geld_ohne_jeden_Hinweis_wird_gefragt(string name, string purpose, int amount) =>
        Of(View(Pay("p", new(2026, 11, 5), -amount, name, purpose)), "p").Category.Should().Be(C.Unknown);

    [Fact]
    public void Was_ueber_ein_Jahr_her_ist_fragt_niemand_mehr() =>
        Of(View(Pay("p", new(2025, 12, 5), -400m, "Anna Beispiel", "Danke")), "p").Should().Be((C.Other, CategoryBasis.Likely));

    [Fact]
    public void Was_viel_ist_richtet_sich_nach_dem_Haushalt()
    {
        Payment[] rich = [.. Enumerable.Range(0, 12).Select(i => Pay($"bonus{i}", new DateOnly(2026, 12, 2).AddMonths(-i), 10_000m, "Arbeitgeber Beispiel GmbH", "Gehalt")), Pay("p", new(2026, 11, 5), -400m, "Anna Beispiel", "Danke")];
        Of(View(rich), "p").Should().Be((C.Other, CategoryBasis.Likely));
    }

    [Fact]
    public void Oft_und_wenig_an_derselben_Kasse_ist_Essen()
    {
        Payment[] visits = [.. Enumerable.Range(0, 8).Select(i => Pay($"p{i}", new DateOnly(2026, 12, 20).AddDays(-9 * i), -7.5m - i, "MB 4711//Musterstadt/DE", "2026-12-20T17:10 Debitk.2 2029-12"))];
        Of(View(visits), "p3").Should().Be((C.Groceries, CategoryBasis.Likely));
        Payment[] lunch = [.. visits.Select(v => v with { Purpose = "2026-12-20T12:20 Debitk.2 2029-12" })];
        Of(View(lunch), "p3").Should().Be((C.EatingOut, CategoryBasis.Likely));
    }

    [Fact]
    public void Eigene_Angaben_und_Antworten_der_KI_gehen_der_Einschaetzung_vor()
    {
        var p = Pay("p", new(2026, 11, 5), -20m, "Anna Beispiel", "Pizza");
        Of(View(CategoryRules.Empty with { Payments = new Dictionary<string, C> { ["p"] = C.Gifts } }, p), "p").Should().Be((C.Gifts, CategoryBasis.ThisPayment));
    }

    [Fact]
    public void Jede_Zahlung_an_einen_Menschen_steht_fuer_sich()
    {
        var view = View(Pay("a", new(2026, 9, 5), -400m, "Anna Beispiel", "Danke"), Pay("b", new(2026, 10, 5), -520m, "Anna Beispiel", "wie besprochen"), Pay("c", new(2026, 11, 5), -7m, "Anna Beispiel", "Netflix Anteil"));
        view.Payments.Where(p => p.Id is "a" or "b" or "c").Should().OnlyContain(p => p.Private && !p.Series);
        Of(view, "a").Category.Should().Be(C.Unknown);
        Of(view, "c").Category.Should().Be(C.Digital);
        Hints.Of(view, null, new IdeasView([], [], []), Today).Unclear.Should().Be(new OpenPayments(2, 920m));
    }

    [Fact]
    public void Gleiche_Betraege_an_einen_Menschen_sind_eine_Frage_und_eine_Regel()
    {
        Payment[] rent = [.. Enumerable.Range(0, 5).Select(i => Pay($"m{i}", new DateOnly(2026, 12, 3).AddMonths(-i), -480m, "Anna Beispiel"))];
        var one = Pay("x", new(2026, 11, 20), -333m, "Anna Beispiel", "Danke");
        var view = View([.. rent, one]);
        view.Payments.Single(p => p.Id == "m2").Series.Should().BeTrue();
        Hints.Of(view, null, new IdeasView([], [], []), Today).Unclear!.Count.Should().Be(2);
        var ruled = View(CategoryRules.Empty with { Merchants = new Dictionary<string, C> { [People.SeriesKey(Merchants.ShopOf(one)!.Key, -480m)] = C.Housing } }, [.. rent, one]);
        Of(ruled, "m2").Should().Be((C.Housing, CategoryBasis.Merchant));
        Of(ruled, "x").Category.Should().Be(C.Unknown);
    }

    [Theory]
    [InlineData("Muster GmbH")]
    [InlineData("Heimatfreunde Musterstadt e.V.")]
    [InlineData("REWE Markt GmbH")]
    [InlineData("Miele Beispiel GmbH")]
    public void Unternehmen_und_Vereine_sind_keine_Menschen(string name) =>
        View(Pay("p", new(2026, 11, 5), -40m, name, "Rechnung")).Payments.Single(p => p.Id == "p").Private.Should().BeFalse();

    [Fact]
    public void Geliehenes_ist_kein_Einkommen_und_wird_in_Raten_zurueckgezahlt()
    {
        var view = View(Pay("lent", new(2026, 9, 10), 3000m, "Anna Beispiel", "wie besprochen"), Pay("r1", new(2026, 11, 3), -1030m, "Anna Beispiel"), Pay("r2", new(2026, 12, 3), -1030m, "Anna Beispiel"));
        Of(view, "lent").Should().Be((C.Borrowed, CategoryBasis.Likely));
        Of(view, "r1").Should().Be((C.Repayment, CategoryBasis.Likely));
        view.Months.Single(m => m.Month == new DateOnly(2026, 9, 1)).Income.Should().Be(2500m);
        view.Months.Single(m => m.Month == new DateOnly(2026, 11, 1)).Spent[C.Repayment].Should().Be(1030m);
    }

    [Fact]
    public void Der_Zweck_Darlehen_genuegt()
    {
        var view = View(Pay("lent", new(2026, 9, 10), 200m, "Anna Beispiel", "Privatdarlehen"), Pay("r1", new(2026, 11, 3), -50m, "Anna Beispiel", "Rückzahlung"));
        (Of(view, "lent"), Of(view, "r1")).Should().Be(((C.Borrowed, CategoryBasis.Name), (C.Repayment, CategoryBasis.Name)));
    }

    [Fact]
    public void Nennt_der_Nutzer_eine_Rate_findet_die_App_das_Geliehene_und_die_anderen_Raten()
    {
        var rules = CategoryRules.Empty with { Payments = new Dictionary<string, C> { ["r1"] = C.Repayment } };
        var view = View(rules, Pay("lent", new(2026, 8, 10), 5000m, "Anna Beispiel"), Pay("r1", new(2026, 11, 3), -700m, "Anna Beispiel"), Pay("r2", new(2026, 12, 3), -650m, "Anna Beispiel"), Pay("film", new(2026, 12, 9), -12m, "Anna Beispiel", "Kino"));
        Of(view, "lent").Category.Should().Be(C.Borrowed);
        Of(view, "r2").Should().Be((C.Repayment, CategoryBasis.Likely));
        Of(view, "film").Category.Should().Be(C.Leisure);
    }

    [Fact]
    public void Ohne_bekannten_Eingang_gelten_aehnliche_Betraege_als_weitere_Raten()
    {
        var rules = CategoryRules.Empty with { Payments = new Dictionary<string, C> { ["r1"] = C.Repayment } };
        var view = View(rules, Pay("r1", new(2026, 10, 3), -700m, "Anna Beispiel"), Pay("r2", new(2026, 11, 3), -680m, "Anna Beispiel"), Pay("x", new(2026, 12, 3), -300m, "Anna Beispiel"));
        Of(view, "r2").Should().Be((C.Repayment, CategoryBasis.Likely));
        Of(view, "x").Category.Should().Be(C.Unknown);
    }

    [Fact]
    public void Eine_Regel_fuer_alles_mit_einem_Menschen_meint_beide_Richtungen()
    {
        var out1 = Pay("r1", new(2026, 11, 3), -700m, "Anna Beispiel", "Danke");
        var rules = CategoryRules.Empty with { Merchants = new Dictionary<string, C> { [Merchants.ShopOf(out1)!.Key] = C.Repayment } };
        var view = View(rules, Pay("lent", new(2026, 8, 10), 2000m, "Anna Beispiel", "bitte schön"), out1);
        (Of(view, "lent"), Of(view, "r1")).Should().Be(((C.Borrowed, CategoryBasis.Merchant), (C.Repayment, CategoryBasis.Merchant)));
    }

    [Fact]
    public void Was_zurueckkommt_mindert_die_Ausgabe_zu_der_es_gehoert()
    {
        var view = View(Pay("a", new(2026, 11, 3), -80m, "Anna Beispiel", "Danke"), Pay("b", new(2026, 11, 9), 30m, "Anna Beispiel", "Rest"));
        view.Months.Single(m => m.Month == new DateOnly(2026, 11, 1)).Spent.Should().BeEquivalentTo(new Dictionary<C, decimal> { [C.Other] = 50m });
    }

    [Fact]
    public void Raten_enden_wenn_alles_zurueckgezahlt_ist()
    {
        Payment[] rates = [.. Enumerable.Range(0, 4).Select(i => Pay($"r{i}", new DateOnly(2026, 12, 3).AddMonths(-i), -500m, "Anna Beispiel", "Rückzahlung Darlehen"))];
        var rate = View([Pay("lent", new(2026, 8, 10), 3000m, "Anna Beispiel", "Darlehen"), .. rates]).Regular.Single(r => r.Category == C.Repayment);
        (rate.Left, rate.Ended).Should().Be((2, false));
        View([Pay("lent", new(2026, 8, 10), 2000m, "Anna Beispiel", "Darlehen"), .. rates]).Regular.Single(r => r.Category == C.Repayment).Ended.Should().BeTrue();
        View(rates).Regular.Single(r => r.Category == C.Repayment).Left.Should().BeNull("wie viel geliehen war, ist nicht bekannt");
    }

    [Fact]
    public void Wer_sich_an_Kosten_beteiligt_verleiht_nichts()
    {
        Payment[] shared = [.. Enumerable.Range(0, 8).Select(i => Pay($"in{i}", new DateOnly(2026, 12, 2).AddMonths(-i), 600m, "Anna Beispiel", "Anteil")), Pay("out", new(2026, 12, 9), -400m, "Anna Beispiel", "Danke")];
        View(shared).Payments.Should().NotContain(p => p.Category == C.Borrowed || p.Category == C.Repayment);
    }

    [Fact]
    public void Gehalt_ist_nie_geliehen() => View(Pay("out", new(2026, 12, 9), -900m, "Arbeitgeber Beispiel GmbH", "Rückzahlung")).Payments.Should().NotContain(p => p.Category == C.Borrowed);

    /// <summary>Eine Vermutung darf keinen Vertrag verdecken und die KI nicht aussperren.</summary>
    [Fact]
    public void Abos_ueber_einen_Zahlungsdienst_werden_weiter_gefunden_und_die_KI_darf_weiter_helfen()
    {
        Payment[] abo = [.. Enumerable.Range(0, 5).Select(i => Pay($"a{i}", new DateOnly(2026, 12, 3).AddMonths(-i), -9.99m, "Muster GmbH", "Rechnung"))];
        var view = View(abo);
        view.Regular.Should().ContainSingle(r => r.Amount == -9.99m);
        ShopSorting.Unknown(view.Known, CategoryRules.Empty).Should().ContainSingle();
    }
}
