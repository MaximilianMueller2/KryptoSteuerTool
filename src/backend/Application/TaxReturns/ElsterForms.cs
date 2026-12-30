using System.Globalization;
using KryptoSteuer.TaxEngine.IncomeTax;
using KryptoSteuer.TaxEngine.Securities;

namespace KryptoSteuer.Application.TaxReturns;

/// <summary>
/// Ordnet Ergebnisse und Angaben den Zeilen der amtlichen Vordrucke zu. Die Nummern stammen aus den Vordrucken 2025 (formulare-bfinv.de, siehe
/// docs/08-steuererklaerung.md); für andere Jahre bleiben sie leer, weil sich Zeilen jedes Jahr verschieben. Volle Euro werden zugunsten gerundet.
/// </summary>
public static class ElsterForms
{
    private static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");

    public static bool LinesVerified(int year) => year == 2025;

    /// <summary>Was die Vordrucke über eine Person brauchen.</summary>
    /// <param name="Name">Vorname, damit in einer gemeinsamen Erklärung klar ist, wessen Wert es ist.</param>
    public sealed record Filer(string Name, ProfileData Profile, IReadOnlySet<ReturnArea> Areas, ReturnInputs Inputs, CryptoFacts Crypto)
    {
        public bool Has(ReturnArea area) => Areas.Contains(area);
        public ReturnInputs Expenses => Has(ReturnArea.Expenses) ? Inputs : new ReturnInputs();
    }

    public static IReadOnlyList<ElsterForm> Build(
        int year, ProfileData profile, IReadOnlySet<ReturnArea> areas, ReturnInputs i, CryptoFacts crypto, IncomeTaxEstimate? estimate, bool separate = false) =>
        Build(year, [new Filer("", profile, areas, i, crypto)], estimate, separate);

    /// <summary>
    /// Eine Erklärung für eine Person oder ein Paar. Je Person gibt es eigene Anlagen N, KAP und KAP-INV; Hauptvordruck, Vorsorgeaufwand, SO und private Ausgaben
    /// füllt ein Paar gemeinsam aus.
    /// </summary>
    /// <param name="separate">Verheiratet, aber jede Person gibt eine eigene Erklärung ab.</param>
    public static IReadOnlyList<ElsterForm> Build(int year, IReadOnlyList<Filer> filers, IncomeTaxEstimate? estimate, bool separate = false)
    {
        var both = filers.Count > 1;
        ElsterForm Own(Filer f, ElsterForm form) => both ? form with { Name = $"{form.Name} · {f.Name}" } : form;
        // Gemeinsame Vordrucke haben je Person eine Spalte; das Feld nennt dann den Namen.
        ElsterForm? Shared(ReturnArea area, Func<Filer, ElsterForm> of)
        {
            var parts = filers.Where(f => f.Has(area)).Select(f => (f.Name, Form: of(f))).ToList();
            if (parts.Count == 0) return null;
            return parts[0].Form with { Lines = parts.SelectMany(p => both ? p.Form.Lines.Select(l => l with { Label = $"{p.Name}: {l.Label}" }) : p.Form.Lines).ToList() };
        }

        var costs = Together(filers.Select(f => f.Expenses).ToList());
        List<ElsterForm?> forms =
        [
            Main(filers[0].Profile, both ? filers[1].Profile : null, separate),
            .. filers.Where(f => f.Has(ReturnArea.Employment)).Select(f => Own(f, Employment(year, f.Inputs))),
            Shared(ReturnArea.Employment, f => Provisions(f.Inputs)),
            Other(filers),
            .. filers.Where(f => f.Has(ReturnArea.Futures) || f.Has(ReturnArea.Securities)).SelectMany(f => new[]
            {
                Own(f, Capital(f.Areas, f.Inputs, f.Crypto, estimate)), Own(f, f.Has(ReturnArea.Securities) ? Funds(ForeignCapital.Of(f.Inputs, f.Crypto)) : new ElsterForm("", "", [])),
            }),
            Special(costs), Household(costs), Burden(costs),
            Shared(ReturnArea.CryptoSpot, f => LossCarry(year, f.Crypto)),
        ];
        var result = forms.Where(f => f is { Lines.Count: > 0 }).Select(f => f!).ToList();
        return LinesVerified(year) ? result : result.Select(f => f with { Lines = f.Lines.Select(l => l with { Line = null }).ToList() }).ToList();
    }

    /// <summary>Private Ausgaben beider Personen; bei einem Paar zählt nur die Summe.</summary>
    internal static ReturnInputs Together(IReadOnlyList<ReturnInputs> all)
    {
        decimal? Sum(Func<ReturnInputs, decimal?> of) => all.Any(i => of(i) is not null) ? all.Sum(i => of(i) ?? 0m) : null;
        return all[0] with
        {
            CraftsmenLabour = Sum(i => i.CraftsmenLabour), HouseholdServices = Sum(i => i.HouseholdServices), Donations = Sum(i => i.Donations), MedicalCosts = Sum(i => i.MedicalCosts),
            MedicalReimbursed = Sum(i => i.MedicalReimbursed), ChurchTaxPaid = Sum(i => i.ChurchTaxPaid), ChurchTaxRefunded = Sum(i => i.ChurchTaxRefunded),
        };
    }

    private static ElsterForm Main(ProfileData p, ProfileData? partner, bool separate)
    {
        var f = new Lines();
        f.Text("4", "Steuernummer", p.TaxNumber);
        f.Text("5", "Finanzamt", p.TaxOffice);
        f.Text("8", "Identifikationsnummer", p.TaxId);
        f.Text("8", "Geburtsdatum", p.BirthDate?.ToString("dd.MM.yyyy", De));
        f.Text("9", "Name", p.LastName);
        f.Text("10", "Vorname", p.FirstName);
        f.Text("11", "Religion", p.Religion, p.Religion == "VD" ? "Bedeutet: keine Kirchensteuer." : null);
        f.Text("12", "Ausgeübter Beruf", p.Occupation);
        f.Text("13", "Straße", p.Street);
        f.Text("14", "Hausnummer", p.HouseNumber);
        f.Text("15", "Postleitzahl", p.PostalCode);
        f.Text("16", "Wohnort", p.City);
        if (partner is not null || separate)
        {
            f.Text("18", "Verheiratet oder verpartnert seit", p.MarriedSince?.ToString("dd.MM.yyyy", De));
            f.Yes("19", separate ? "Einzelveranlagung von Ehegatten / Lebenspartnern" : "Zusammenveranlagung",
                separate ? "Beide geben eine eigene Erklärung ab und kreuzen hier dasselbe an." : null);
        }

        if (partner is not null)
        {
            f.Text("20", "Zweite Person: Identifikationsnummer", partner.TaxId);
            f.Text("20", "Zweite Person: Geburtsdatum", partner.BirthDate?.ToString("dd.MM.yyyy", De));
            f.Text("21", "Zweite Person: Name", partner.LastName);
            f.Text("22", "Zweite Person: Vorname", partner.FirstName);
            f.Text("23", "Zweite Person: Religion", partner.Religion, partner.Religion == "VD" ? "Bedeutet: keine Kirchensteuer." : null);
            f.Text("24", "Zweite Person: Ausgeübter Beruf", partner.Occupation);
        }

        f.Text("30", "IBAN (für die Erstattung)", p.Iban);
        return f.Form("Hauptvordruck ESt 1 A", "Persönliche Angaben und Bankverbindung", "Mein ELSTER füllt viele dieser Felder aus deinem Benutzerkonto vor.");
    }

    private static ElsterForm Employment(int year, ReturnInputs i)
    {
        const string Known = "Steht meist schon beim Finanzamt; in Mein ELSTER über den Belegabruf übernehmen.";
        var f = new Lines();
        f.Down("5", "Bruttoarbeitslohn", i.GrossWage, Known);
        f.Cents("6", "Lohnsteuer", i.WageTax, Known);
        f.Cents("7", "Solidaritätszuschlag", i.WageSoli, Known);
        f.Cents("8", "Kirchensteuer", i.WageChurchTax, Known);
        f.Down("20", "Kurzarbeitergeld und ähnliche Leistungen", i.WageReplacement, "Nr. 15 der Lohnsteuerbescheinigung. " + Known);

        var e = ReturnEstimate.WorkExpenses(year, i);
        var rules = IncomeTaxRules.For(year);
        var unionOnTop = rules?.UnionFeesOnTop ?? false;
        var needed = rules is null || e.Total + (unionOnTop ? 0m : i.UnionFees ?? 0m) > rules.WorkAllowance;
        if (needed && i is { CommuteKilometres: > 0, CommuteDays: > 0 })
        {
            f.Number("29", "Weg zur Arbeit: aufgesucht an Tagen", i.CommuteDays, "Die Adresse der Arbeitsstätte gehört in Zeile 27. Das Finanzamt berechnet die Pauschale.");
            f.Number("30", "Weg zur Arbeit: Entfernung in km (einfach)", i.CommuteKilometres);
            f.Number(i.CommuteByCar ? "31" : "33", i.CommuteByCar ? "davon mit eigenem oder überlassenem Pkw (km)" : "davon mit Bus, Bahn, Fahrrad oder zu Fuß (km)", i.CommuteKilometres);
        }

        if (needed)
        {
            f.Up("51", "Fahrtkostenzuschuss, steuerfrei ersetzt", i.CommuteTaxFree, "Nr. 17 der Lohnsteuerbescheinigung, linkes Feld. " + Known);
            f.Up("51", "Fahrtkostenzuschuss, pauschal besteuert", i.CommuteFlatTaxed, "Nr. 18 der Lohnsteuerbescheinigung, rechtes Feld. " + Known);
        }

        if (needed || unionOnTop) f.Up("53", "Beiträge zu Berufsverbänden (Gewerkschaft)", i.UnionFees);
        if (needed)
        {
            f.Up("54", "Arbeitsmittel", i.WorkEquipment, "Bezeichnung eintragen, z. B. Notebook, Fachliteratur.");
            f.Number("58", "Homeoffice: Anzahl Tage", i.HomeOfficeDays, "Ohne eigenen Arbeitsplatz im Betrieb gehört die Zahl in die nächste Zeile (59).");
            f.Up("60", "Fortbildungskosten", i.Training);
            f.Up("62", "Weitere Werbungskosten", i.OtherWorkExpenses, "Bezeichnung eintragen, z. B. Bewerbungen.");
        }

        return f.Form("Anlage N", "Arbeitslohn und Werbungskosten",
            needed ? null : $"Deine Werbungskosten liegen unter dem Pauschbetrag von {rules!.WorkAllowance.ToString("N0", De)} €. Den zieht das Finanzamt von selbst ab, einzutragen ist dafür nichts.");
    }

    private static ElsterForm Provisions(ReturnInputs i)
    {
        const string Known = "Aus der Lohnsteuerbescheinigung; steht meist schon beim Finanzamt.";
        var f = new Lines();
        f.Up("4", "Rentenversicherung, Arbeitnehmeranteil", i.PensionEmployee, Known);
        f.Up("9", "Rentenversicherung, Arbeitgeberanteil", i.PensionEmployer ?? i.PensionEmployee,
            i.PensionEmployer is null ? "Nr. 22 der Lohnsteuerbescheinigung, in der Regel gleich hoch wie dein Anteil. " + Known : Known);
        f.Up("11", "Gesetzliche Krankenversicherung", i.HealthEmployee, Known);
        f.Up("13", "Pflegeversicherung", i.CareEmployee, Known);
        f.Down("34", "Steuerfreier Zuschuss zur gesetzlichen Krankenversicherung", i.HealthSubsidy, "Nr. 24 a der Lohnsteuerbescheinigung. " + Known);
        f.Down("36", "Steuerfreier Zuschuss zur Pflegeversicherung", i.CareSubsidy, "Nr. 24 c der Lohnsteuerbescheinigung. " + Known);
        f.Up("43", "Arbeitslosenversicherung", i.UnemploymentEmployee, Known);
        return f.Form("Anlage Vorsorgeaufwand", "Versicherungen");
    }

    private static ElsterForm Other(IReadOnlyList<Filer> filers)
    {
        var form = Other(filers[0].Areas, filers[0].Crypto, false);
        if (filers.Count == 1) return form;
        // Verkäufe: Der Vordruck hat Platz für einen einzelnen Verkauf, alle weiteren beider Personen stehen als Summe in ihrer Spalte.
        var second = Other(filers[1].Areas, filers[1].Crypto, form.Lines.Any(l => l.Line == "45"));
        return form with { Lines = [.. Named(filers[0], form), .. Named(filers[1], second)] };

        static IEnumerable<ElsterLine> Named(Filer p, ElsterForm f) => f.Lines.Select(l => l with { Label = $"{p.Name}: {l.Label}" });
    }

    /// <param name="onlySum">Der Platz für den einzelnen Verkauf ist schon belegt.</param>
    private static ElsterForm Other(IReadOnlySet<ReturnArea> areas, CryptoFacts c, bool onlySum)
    {
        var f = new Lines();
        var net22 = c.Section22Income - c.Section22Expenses;
        if (areas.Contains(ReturnArea.CryptoIncome) && c.Section22Income > 0m && !(c.Section22BelowLimit && net22 >= 0m))
        {
            f.Yes("14", "Einnahmen aus Kryptowerten");
            f.Down("15", "Einnahmen aus Kryptowerten (Staking, Lending u. a.)", c.Section22Income);
            f.Down("18", "Summe der Einnahmen", c.Section22Income);
            f.Up("19", "Werbungskosten", c.Section22Expenses);
            f.Down("20", "Einkünfte", Math.Floor(c.Section22Income) - Math.Ceiling(c.Section22Expenses));
        }

        if (areas.Contains(ReturnArea.CryptoSpot) && c.Disposals.Count > 0 && !(c.Section23BelowLimit && c.Section23Total >= 0m))
        {
            const string Sheet = "Laut Einzelaufstellung im Steuerreport; den Report als Beleg mitschicken.";
            if (onlySum)
            {
                f.Down("59", c.Disposals.Count == 1 ? "Gewinn / Verlust aus einer Veräußerung" : $"Gewinne / Verluste aus {c.Disposals.Count} Veräußerungen", c.Disposals.Sum(d => d.GainEur), Sheet);
                return f.Form("Anlage SO", "");
            }

            var first = c.Disposals[0];
            var rest = c.Disposals.Skip(1).ToList();
            var gain = Math.Floor(first.ProceedsEur) - Math.Ceiling(first.CostEur) - Math.Ceiling(first.FeeEur);
            f.Yes("45", "Veräußerung von Kryptowerten");
            f.Text("46", "Bezeichnung", first.Asset, rest.Count > 0 ? "Der erste Verkauf steht einzeln, alle weiteren als Summe in Zeile 59." : null);
            f.Text("47", "Zeitpunkt der Anschaffung / Veräußerung", $"{first.Acquired.ToString("dd.MM.yyyy", De)} / {first.Disposed.ToString("dd.MM.yyyy", De)}");
            f.Down("48", "Veräußerungspreis", first.ProceedsEur);
            f.Up("49", "Anschaffungskosten", first.CostEur, "Einschließlich Kaufgebühren.");
            f.Up("50", "Werbungskosten", first.FeeEur, "Verkaufsgebühren.");
            f.Down("51", "Gewinn / Verlust", gain);
            f.Down("58", "Zurechnung des Betrags aus Zeile 51", gain);
            if (rest.Count > 0)
                f.Down("59", rest.Count == 1 ? "Gewinn / Verlust aus einer weiteren Veräußerung" : $"Gewinne / Verluste aus {rest.Count} weiteren Veräußerungen", rest.Sum(d => d.GainEur), Sheet);
        }

        return f.Form("Anlage SO", "Kryptowerte: Verkäufe (§ 23) und Zuflüsse (§ 22 Nr. 3)");
    }

    private static ElsterForm Capital(IReadOnlySet<ReturnArea> areas, ReturnInputs i, CryptoFacts c, IncomeTaxEstimate? estimate)
    {
        var f = new Lines();
        var securities = areas.Contains(ReturnArea.Securities);
        var futures = areas.Contains(ReturnArea.Futures) && (c.FuturesNet != 0m || c.FuturesLosses != 0m);
        var domestic = securities && (i.DomesticIncome > 0m || i.DomesticLossesOther > 0m || i.DomesticLossesStocks > 0m || i.WithheldTax > 0m);
        var abroad = securities ? ForeignCapital.Of(i, c) : ForeignCapital.None;
        var foreign = abroad is not { Income: 0m, StockGains: 0m, StockLosses: 0m, OtherLosses: 0m };
        if (estimate is { TariffForCapital: true } && (domestic || futures || foreign))
            f.Yes("4", "Günstigerprüfung beantragen", "Dein persönlicher Steuersatz ist günstiger als 25 %. Dafür müssen alle Kapitalerträge erklärt sein.");
        else if (domestic)
            f.Yes("5", "Überprüfung des Steuereinbehalts beantragen", "So werden Verluste und ein nicht genutzter Pauschbetrag mit der einbehaltenen Steuer verrechnet.");

        if (domestic)
        {
            f.Down("7", "Kapitalerträge laut Steuerbescheinigung", i.DomesticIncome);
            f.Down("8", "darin Gewinne aus Aktien", i.DomesticStockGains);
            f.Up("12", "Nicht ausgeglichene Verluste ohne Aktien", i.DomesticLossesOther, "Nur mit Verlustbescheinigung des Brokers.");
            f.Up("13", "Nicht ausgeglichene Verluste aus Aktien", i.DomesticLossesStocks, "Nur mit Verlustbescheinigung des Brokers.");
            f.Up("16", "Genutzter Sparer-Pauschbetrag (erklärte Erträge)", i.AllowanceUsed);
        }

        if (securities && i.AllowanceUsedElsewhere > 0m)
            f.Up("17", "Genutzter Sparer-Pauschbetrag (nicht erklärte Erträge)", i.AllowanceUsedElsewhere);

        if (futures || foreign)
        {
            var net = (futures ? c.FuturesNet : 0m) + abroad.Net;
            f.Down("19", "Ausländische Kapitalerträge ohne deutschen Steuerabzug", net,
                futures ? "Ergebnis der Krypto-Futures nach Gebühren und Funding" + (foreign ? " zusammen mit dem Auslandsdepot." : ".") : null, always: true);
            f.Down("20", "darin Gewinne aus Aktien", abroad.StockGains);
            f.Up("22", "darin Verluste ohne Aktien", (futures ? c.FuturesLosses : 0m) + abroad.OtherLosses, "Summe der Verlust-Positionen; in Zeile 19 bereits abgezogen.");
            f.Up("23", "darin Verluste aus Aktien", abroad.StockLosses);
        }

        if (domestic)
        {
            f.Cents("37", "Kapitalertragsteuer", i.WithheldTax);
            f.Cents("38", "Solidaritätszuschlag", i.WithheldSoli);
            f.Cents("39", "Kirchensteuer", i.WithheldChurchTax);
            f.Cents("40", "Angerechnete ausländische Steuer", i.CreditedForeignTax);
            f.Cents("41", "Anrechenbare, noch nicht angerechnete ausländische Steuer", i.CreditableForeignTax);
        }

        return f.Form("Anlage KAP", "Kapitalerträge: Futures, Aktien und ETF");
    }

    /// <summary>Fondsarten in der Reihenfolge des Vordrucks: Zeilen für Ausschüttung, Vorabpauschale und Verkauf.</summary>
    private static readonly (SecurityKind Kind, string Name, string Paid, string Advance, string Sold)[] FundLines =
    [
        (SecurityKind.EquityFund, "Aktienfonds", "4", "9", "14"), (SecurityKind.MixedFund, "Mischfonds", "5", "10", "17"), (SecurityKind.PropertyFund, "Immobilienfonds", "6", "11", "20"),
        (SecurityKind.ForeignPropertyFund, "Auslands-Immobilienfonds", "7", "12", "23"), (SecurityKind.OtherFund, "sonstigen Investmentfonds", "8", "13", "26"),
    ];

    private static ElsterForm Funds(ForeignCapital abroad)
    {
        var f = new Lines();
        var rows = FundLines.Select(l => (Line: l, Year: abroad.Funds.FirstOrDefault(x => x.Kind == l.Kind))).Where(x => x.Year is not null).ToList();
        foreach (var (l, y) in rows) f.Down(l.Paid, $"Ausschüttungen aus {l.Name}", y!.Distributions);
        foreach (var (l, y) in rows) f.Down(l.Advance, $"Vorabpauschalen aus {l.Name}", y!.Advance);
        foreach (var (l, y) in rows) f.Down(l.Sold, $"Gewinne / Verluste aus dem Verkauf von {l.Name}", y!.Gains - y.Losses);
        return f.Form("Anlage KAP-INV", "ETF und Fonds in einem Depot ohne deutschen Steuerabzug", "Vor Teilfreistellung; den steuerfreien Teil zieht das Finanzamt ab.");
    }

    private static ElsterForm Special(ReturnInputs i)
    {
        var f = new Lines();
        f.Up("4", "Kirchensteuer: gezahlt", i.ChurchTaxPaid, "Ohne die von Lohn und Kapitalerträgen einbehaltene Kirchensteuer.");
        f.Down("4", "Kirchensteuer: erstattet", i.ChurchTaxRefunded);
        f.Up("5", "Spenden und Mitgliedsbeiträge", i.Donations);
        return f.Form("Anlage Sonderausgaben", "Spenden und Kirchensteuer");
    }

    private static ElsterForm Household(ReturnInputs i)
    {
        var f = new Lines();
        f.Up("5", "Haushaltsnahe Dienstleistungen", i.HouseholdServices);
        f.Up("6", "Handwerkerleistungen (nur Lohnanteil)", i.CraftsmenLabour, "Nur mit Rechnung und Überweisung, keine Barzahlung.");
        return f.Form("Anlage Haushaltsnahe Aufwendungen", "Handwerker und Hilfe im Haushalt");
    }

    private static ElsterForm Burden(ReturnInputs i)
    {
        var f = new Lines();
        if (i.MedicalCosts > 0m)
        {
            f.Up("24", "Krankheitskosten: Summe der Aufwendungen", i.MedicalCosts);
            f.Down("25", "Krankheitskosten: Erstattungen", i.MedicalReimbursed ?? 0m, null, always: true);
        }

        return f.Form("Anlage Außergewöhnliche Belastungen", "Krankheitskosten");
    }

    private static ElsterForm LossCarry(int year, CryptoFacts c)
    {
        var f = new Lines();
        if (c.LossCarryIn > 0m) f.Yes("17", $"Verlustvortrag zum 31.12.{year - 1} wurde festgestellt",
            $"Verlust aus privaten Veräußerungsgeschäften: {c.LossCarryIn.ToString("N2", De)} €. Nur ankreuzen, wenn es dazu einen Feststellungsbescheid gibt.");
        return f.Form("Anlage Sonstiges", "Verlustvortrag aus dem Vorjahr");
    }

    /// <summary>Sammelt Zeilen; leere und Null-Werte entfallen.</summary>
    private sealed class Lines
    {
        private readonly List<ElsterLine> _lines = [];

        public void Text(string line, string label, string? value, string? hint = null)
        {
            if (!string.IsNullOrWhiteSpace(value)) _lines.Add(new ElsterLine(line, label, value.Trim(), value.Trim(), hint));
        }

        public void Yes(string line, string label, string? hint = null) => _lines.Add(new ElsterLine(line, label, "1 = Ja", "1", hint));

        /// <summary>Einnahmen und Ergebnisse: auf volle Euro abgerundet.</summary>
        public void Down(string line, string label, decimal? value, string? hint = null, bool always = false) => Whole(line, label, value, Math.Floor, hint, always);

        /// <summary>Kosten, Abzüge und Verluste: auf volle Euro aufgerundet.</summary>
        public void Up(string line, string label, decimal? value, string? hint = null) => Whole(line, label, value, Math.Ceiling, hint, false);

        public void Number(string line, string label, int? value, string? hint = null) => Whole(line, label, value, v => v, hint, false);

        public void Cents(string line, string label, decimal? value)
            => Cents(line, label, value, null);

        public void Cents(string line, string label, decimal? value, string? hint)
        {
            if (value is null or 0m) return;
            _lines.Add(new ElsterLine(line, label, value.Value.ToString("N2", De), value.Value.ToString("0.00", De), hint));
        }

        private void Whole(string line, string label, decimal? value, Func<decimal, decimal> round, string? hint, bool always)
        {
            if (value is null || (value == 0m && !always)) return;
            var rounded = round(value.Value);
            _lines.Add(new ElsterLine(line, label, rounded.ToString("N0", De), rounded.ToString("0", De), hint));
        }

        public ElsterForm Form(string name, string title, string? note = null) => new(name, title, _lines, note);
    }
}
