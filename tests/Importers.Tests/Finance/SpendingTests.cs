using KryptoSteuer.Application.Banking;
using KryptoSteuer.Application.Finance;
using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;
using C = KryptoSteuer.Application.Finance.PaymentCategory;

namespace KryptoSteuer.Importers.Tests.Finance;

/// <summary>Zahlungen mit Kategorie; alle Daten sind erfunden.</summary>
public class SpendingTests
{
    private static readonly Guid Giro = Guid.NewGuid(), Card = Guid.NewGuid();
    private static readonly DateOnly Today = new(2026, 12, 29);
    private int _ids;

    private Payment Bank(decimal amount, string? name, string? purpose = null, string day = "2026-12-01", bool own = false) =>
        new($"b{_ids++}", Giro, DateOnly.Parse(day), amount) { Merchant = name, Purpose = purpose, Move = own ? new(null, null, OwnMoveBasis.Iban, false) : null };

    private Payment Paid(decimal amount, string? name, string? code, string day = "2026-12-01") => new($"c{_ids++}", Card, DateOnly.Parse(day), amount) { Merchant = name, Code = code, Card = true };

    private static CategoryRules Rules(string? merchant = null, string? payment = null, C category = C.Leisure) =>
        new(merchant is null ? new Dictionary<string, C>() : new() { [merchant] = category }, payment is null ? new Dictionary<string, C>() : new() { [payment] = category });

    [Theory]
    [InlineData("5411", C.Groceries)]
    [InlineData("5812", C.EatingOut)]
    [InlineData("5541", C.Transport)]
    [InlineData("3058", C.Travel)]
    [InlineData("7011", C.Travel)]
    [InlineData("5712", C.Housing)]
    [InlineData("5818", C.Digital)]
    [InlineData("5912", C.Health)]
    [InlineData("7832", C.Leisure)]
    [InlineData("5945", C.Leisure)]
    [InlineData("6300", C.Insurance)]
    [InlineData("8220", C.Education)]
    [InlineData("9399", C.Government)]
    [InlineData("6011", C.Cash)]
    [InlineData("6051", C.Moved)]
    [InlineData("5651", C.Shopping)]
    [InlineData("7399", C.Other)]
    [InlineData("0000", C.Unknown)]
    [InlineData("abc", C.Unknown)]
    [InlineData(null, C.Unknown)]
    public void Branchencode_bestimmt_die_Kategorie(string? code, C expected) => Categorizer.Of(Paid(-10m, "Fantasiename", code), CategoryRules.Empty).Category.Should().Be(expected);

    [Theory]
    [InlineData("REWE Markt GmbH", null, C.Groceries)]
    [InlineData("Rewe-Center 0815", null, C.Groceries)]
    [InlineData("UBER EATS", null, C.EatingOut)]
    [InlineData("Uber BV", null, C.Transport)]
    [InlineData("Aldi Talk", null, C.Digital)]
    [InlineData("Müller Hausverwaltung", null, C.Housing)]
    [InlineData("Erika Muster", "Miete Dezember", C.Housing)]
    [InlineData("Rundfunk ARD, ZDF, DRadio", null, C.Housing)]
    [InlineData("Erika Muster", "Danke für den Abend", C.Unknown)]
    [InlineData("Shellfisch Bar", null, C.Unknown)]
    [InlineData(null, "Bargeldauszahlung", C.Cash)]
    [InlineData("PayPal Europe S.a.r.l.", "1234567 PP.8901.PP . Netflix.com, Ihr Einkauf bei Netflix.com", C.Digital)]
    [InlineData("PayPal Beispiel S.a.r.l. et Cie S.C.A.", "1234567/PP.8901.PP/. , Ihr Einkauf bei", C.Unknown)]
    [InlineData("C&A Mode GmbH", null, C.Shopping)]
    [InlineData("1&1 Telecom GmbH", null, C.Digital)]
    [InlineData("Muster/Beispielweg 1 1/Musterhausen/DE", null, C.Unknown)]
    [InlineData("GA NR00001234 BLZ10020030 2", "01.12/10.00UHR MUSTERHAUSEN", C.Cash)]
    [InlineData("Gasthof Muster/Dorfplatz 1/Musterdorf/DE", null, C.EatingOut)]
    [InlineData("PARKHAUS MUSTER//MUSTERSTADT/DE", null, C.Transport)]
    [InlineData("Muster Sport GmbH", "Fitness Zone Musterhausen", C.Leisure)]
    [InlineData("MUELLER SAGT DANKE/Musterstr. 3/Musterhausen/DE", null, C.Health)]
    [InlineData("Erika Müller", null, C.Unknown)]
    [InlineData(null, null, C.Unknown)]
    public void Ohne_Code_zaehlt_der_Name_und_dann_der_Zweck(string? name, string? purpose, C expected) =>
        Categorizer.Of(Bank(-10m, name, purpose), CategoryRules.Empty).Category.Should().Be(expected);

    [Theory]
    [InlineData("REWE Markt 1234", "REWE MARKT 0815")]
    [InlineData("SumUp  *Café Blau", "CAFE BLAU GmbH")]
    [InlineData("PAYPAL *STEAM GAMES", "Steam Games")]
    public void Schreibweisen_desselben_Haendlers_fallen_zusammen(string one, string other) =>
        Merchants.KeyOf(Paid(-1m, one, null)).Should().NotBeNull().And.Be(Merchants.KeyOf(Paid(-1m, other, null)));

    [Theory]
    [InlineData("Kaufland Beispielstadt//Beispielstadt/DE", "Kaufland")]
    [InlineData("REWE SAGT DANKE. 12345678/Beispielweg/Musterhausen Nord /DE", "REWE")]
    [InlineData("Lidl sagt Danke", "Lidl")]
    [InlineData("EDEKA Muster/Beispielstr. 7/Musterhausen/DE", "EDEKA")]
    [InlineData("E-Center Muster", "EDEKA")]
    [InlineData("AMZN Mktp DE*1A2B3C", "Amazon")]
    [InlineData("AMAZON.DE*4D5E6F", "Amazon")]
    [InlineData("Amazon Prime*7G8H", "Amazon Prime*7G8H")]
    [InlineData("ALDI TALK", "ALDI TALK")]
    [InlineData("McDonald's Deutschland", "McDonald’s")]
    [InlineData("Shellfisch Bar", "Shellfisch Bar")]
    [InlineData("Blumen Fantasie/Beispielweg 3/Musterhausen/DE", "Blumen Fantasie")]
    [InlineData("Backstube Muster Bad Beispiel//Bad Beispiel/DE", "Backstube Muster")]
    [InlineData("Bad Beispiel//Bad Beispiel/DE", "Bad Beispiel")]
    [InlineData("1/2 Laden//Musterhausen/DE", "1/2 Laden//Musterhausen/DE")]
    [InlineData("Miete/Nebenkosten", "Miete/Nebenkosten")]
    [InlineData("SumUp  *Café Blau", "Café Blau")]
    public void Filialen_und_Anschriften_gehoeren_zum_selben_Laden(string name, string shop) => Merchants.ShopOf(Paid(-1m, name, null))!.Name.Should().Be(shop);

    [Fact]
    public void Eine_Regel_gilt_fuer_alle_Filialen_und_alte_Regeln_gelten_weiter()
    {
        Payment north = Bank(-3m, "Kaufland Nordheim//Nordheim/DE"), south = Bank(-4m, "Kaufland Suedheim//Suedheim/DE");
        var both = new[] { north, south };
        Categorizer.All(both, Rules("KAUFLAND")).Should().OnlyContain(p => p.Category == C.Leisure && p.Basis == CategoryBasis.Merchant);
        Categorizer.All(both, Rules(Merchants.KeyOf(north))).Select(p => p.Category).Should().Equal(C.Leisure, C.Groceries);

        var view = Spending.Build(both, CategoryRules.Empty, Today, null, 0, Today)!;
        view.Payments.Should().OnlyContain(p => p.Alike == 2 && p.Shop == new Shop("KAUFLAND", "Kaufland"));
    }

    [Fact]
    public void Haendler_nur_aus_Ziffern_behaelt_seine_Kennung() => Merchants.KeyOf(Bank(-1m, "1&1")).Should().Be("1 1");

    [Fact]
    public void Eigene_Angaben_gehen_vor()
    {
        var p = Paid(-20m, "Kiosk 7", "5411");
        Categorizer.Of(p, Rules("KIOSK")).Should().Be((C.Leisure, CategoryBasis.Merchant));
        Categorizer.Of(p, new(new Dictionary<string, C> { ["KIOSK"] = C.Leisure }, new Dictionary<string, C> { [p.Id] = C.Travel })).Should().Be((C.Travel, CategoryBasis.ThisPayment));
        Categorizer.Of(p, CategoryRules.Empty).Should().Be((C.Groceries, CategoryBasis.MerchantCode));
    }

    [Fact]
    public void Eingang_ist_Erstattung_beim_selben_Haendler_sonst_Einnahme()
    {
        var payments = new[] { Bank(-80m, "Zalando SE"), Bank(30m, "ZALANDO SE"), Bank(2_000m, "Muster Arbeitgeber", "Gehalt"), Bank(500m, "Eigenes Konto", own: true), Paid(5m, null, null), Bank(12m, "Amazon") };
        Categorizer.All(payments, CategoryRules.Empty).Select(p => p.Category).Should().Equal(C.Shopping, C.Shopping, C.Income, C.Moved, C.Unknown, C.Income);
    }

    [Fact]
    public void Monate_ohne_Luecken_mit_Erstattungen_und_ohne_Umbuchungen()
    {
        var view = Spending.Build([
            Paid(-50m, "Markt", "5411", "2026-10-02"), Paid(10m, "Markt", "5411", "2026-10-05"), Paid(-200m, "Boerse", "6051", "2026-10-05"),
            Bank(-30m, "Unbekannt", day: "2026-12-02"), Bank(1_000m, "Arbeit", day: "2026-12-02"), Bank(-999m, "Vorgemerkt", day: "2027-01-02"),
        ], CategoryRules.Empty, Today, null, 0, Today)!;

        view.Months.Select(m => m.Month).Should().Equal(new DateOnly(2026, 10, 1), new DateOnly(2026, 11, 1), new DateOnly(2026, 12, 1));
        view.Months[0].Spent.Should().BeEquivalentTo(new Dictionary<C, decimal> { [C.Groceries] = 40m });
        view.Months[1].Spent.Should().BeEmpty();
        view.Months[2].Spent.Should().BeEquivalentTo(new Dictionary<C, decimal> { [C.Unknown] = 30m });
        view.Months[2].Income.Should().Be(1_000m);
        view.Payments.Should().HaveCount(5);
        view.Payments.First(p => p.Merchant == "Markt").Alike.Should().Be(2);
    }

    private Payment Own(decimal amount, string day, Guid account) => new($"o{_ids++}", account, DateOnly.Parse(day), amount) { Move = new(null, null, OwnMoveBasis.SameDay, false) };

    [Fact]
    public void Vom_Hauptkonto_auf_ein_anderes_eigenes_Konto_heisst_gespart()
    {
        var savings = Guid.NewGuid();
        Payment[] payments = [
            Bank(2_000m, "Muster Arbeitgeber", "Gehalt", day: "2026-11-01"), Own(-500m, "2026-11-02", Giro), Own(500m, "2026-11-02", savings), Bank(-100m, "Trade Republic", day: "2026-11-03"), Bank(-25m, "Unbekannt", "Tagesgeld", day: "2026-11-04"),
            Own(200m, "2026-12-01", Giro), Own(-200m, "2026-12-01", savings), Bank(50m, "Trade Republic", day: "2026-12-02"), Bank(9_000m, "Verkauf Auto", day: "2026-12-03") with { AccountId = savings },
        ];

        var view = Spending.Build(payments, CategoryRules.Empty, Today, new(2026, 11, 1), 0, Today)!;
        view.Main.Should().BeEquivalentTo(new { AccountId = Giro, Chosen = false });
        view.Months.Select(m => (m.Saved, m.Income)).Should().Equal((625m, 2_000m), (-250m, 9_000m));
        view.Months.Should().OnlyContain(m => m.Spent.Count == 0);

        // Mit dem anderen Konto als Hauptkonto dreht sich die Richtung.
        var turned = Spending.Build(payments, CategoryRules.Empty, Today, new(2026, 11, 1), 0, Today, savings)!;
        turned.Main!.Chosen.Should().BeTrue();
        turned.Months.Select(m => m.Saved).Should().Equal(-375m, 150m);
        Spending.Build(payments, CategoryRules.Empty, Today, new(2026, 11, 1), 0, Today, Guid.NewGuid())!.Main!.Chosen.Should().BeFalse("ein gelöschtes Konto zählt nicht mehr");
    }

    [Fact]
    public void Zinsen_aufs_Tagesgeld_sind_Einnahmen_und_kein_Zurueckholen() =>
        Categorizer.All([Bank(3m, "Musterbank", "Zinsen Tagesgeld")], CategoryRules.Empty).Single().Category.Should().Be(C.Income);

    [Fact]
    public void Ohne_Zahlungen_gibt_es_nichts() => Spending.Build([], CategoryRules.Empty, Today, null, 0, Today).Should().BeNull();

    [Fact]
    public void Zahlungen_entstehen_aus_Karten_und_Bankumsaetzen_und_kennen_eigene_Ueberweisungen()
    {
        const string own = "DE02120300000000202051";
        var savings = Guid.NewGuid();
        BankMoveEntry Move(string key, Guid account, decimal amount, string? iban, string currency = "EUR") => new(key, new(account, new(2026, 12, 3), amount, currency), new("Name", "Zweck", iban, null, null));
        var input = new CashFlowInput([], new Dictionary<Guid, Asset>(), Today)
        {
            Banks = new HashSet<Guid> { Giro, savings }, OwnIbans = new Dictionary<string, Guid> { [own] = savings },
            Moves = [Move("1", Giro, -300m, own), Move("2", Giro, -40m, "DE89370400440532013000"), Move("3", Giro, -5m, null, "USD"), Move("4", Guid.NewGuid(), -5m, null)],
            Cards = [new(Card, new(2026, 12, 4, 23, 30, 0, TimeSpan.Zero), -9m) { Key = "k", Merchant = "Laden", Code = "5411" }],
        };

        var payments = Payments.From(input);

        payments.Select(p => (p.Amount, p.Own, p.Card)).Should().Equal((-9m, false, true), (-300m, true, false), (-40m, false, false));
        // 23:30 UTC ist in Berlin schon der nächste Tag.
        payments[0].Day.Should().Be(new DateOnly(2026, 12, 5));
        payments.Select(p => p.Id).Should().OnlyHaveUniqueItems();
    }

    // Zweitname im Zweck der Bank nur, wo er etwas sagt. Alle Namen sind erfunden oder Marken.
    [Theory]
    [InlineData("Kaufhaus Muster", false, C.Shopping)]
    [InlineData("HUGENDUBEL MUSTERSTADT", true, C.Leisure)]
    [InlineData("Intersport Beispiel e.K./Musterweg 1/Musterstadt/DE", false, C.Leisure)]
    [InlineData("INTERSPORT MUSTER GMBH", false, C.Leisure)]
    [InlineData("INTERSPORT MUSTER", false, C.Unknown)]
    [InlineData("Adler Reinigung", true, C.Housing)]
    [InlineData("Adler Muster", true, C.Unknown)]
    [InlineData("REMA 1000 Musterby//Musterby/NO", false, C.Groceries)]
    [InlineData("Walmart Supercenter", true, C.Groceries)]
    [InlineData("永辉超市", true, C.Groceries)]
    [InlineData("Mercadona", true, C.Groceries)]
    [InlineData("Mercadona", false, C.Unknown)]
    [InlineData("Kiwi Muster", true, C.Unknown)]
    [InlineData("Müller, Anna", false, C.Unknown)]
    [InlineData("Christ Juweliere", true, C.Shopping)]
    [InlineData("Tierarztpraxis Muster", false, C.Pets)]
    [InlineData("Klarna Bank AB", false, C.Unknown)]
    public void Marken_aus_der_Liste_gelten_nur_fuer_Unternehmen(string merchant, bool card, C category) =>
        Categorizer.Of(new("p", Guid.Empty, new(2026, 1, 5), -20m) { Merchant = merchant, Card = card }, CategoryRules.Empty).Category.Should().Be(category);

    [Theory]
    [InlineData("Kreditrate 01/2026", C.Loans)]
    [InlineData("Spende Tierheim", C.Gifts)]
    [InlineData("Grundsteuer 1. Quartal", C.Government)]
    public void Der_Zweck_hilft_wenn_der_Name_nichts_verraet(string purpose, C category) =>
        Categorizer.Of(new("p", Guid.Empty, new(2026, 1, 5), -20m) { Merchant = "Fantasie Nord", Purpose = purpose }, CategoryRules.Empty).Category.Should().Be(category);

    [Fact]
    public void Eigene_Namen_ersetzen_die_Schreibweise_der_Bank_ueberall()
    {
        var garage = Enumerable.Range(1, 5).Select(m => new Payment($"g{m}", Guid.Empty, new(2026, m, 3), -60m) { Merchant = "FNTS 4711 Nord" });
        var paypal = new[] { new Payment("x1", Guid.Empty, new(2026, 5, 4), -12m) { Merchant = "PayPal Europe" }, new Payment("x2", Guid.Empty, new(2026, 5, 9), -30m) { Merchant = "PayPal Europe" } };
        var rules = CategoryRules.Empty with { Names = new Dictionary<string, string> { ["FNTS NORD"] = "Garage", ["x1"] = "Buch für Kim" } };

        var view = Spending.Build([.. garage, .. paypal], rules, new(2026, 5, 20), null, 0, new(2026, 5, 21))!;

        view.Payments.Where(p => p.Id.StartsWith('g')).Should().OnlyContain(p => p.Named && p.Shop!.Name == "Garage" && p.Merchant == "FNTS 4711 Nord");
        view.Regular.Should().ContainSingle().Which.Should().Match<RegularPayment>(r => r.Merchant == "Garage" && r.Id == "FNTS NORD");
        view.Payments.Single(p => p.Id == "x1").Shop.Should().Be(new Shop("payment:x1", "Buch für Kim"));
        view.Payments.Single(p => p.Id == "x2").Named.Should().BeFalse();
        // Hinter einem Zahlungsdienst kann jedes Mal ein anderer Laden stecken: zwei Fragen, der Rest ist eine.
        Hints.Of(view, null, new IdeasView([], [], []), new(2026, 5, 21)).Unclear.Should().Be(new OpenPayments(3, 342m));
    }
}
