using C = KryptoSteuer.Application.Finance.PaymentCategory;

namespace KryptoSteuer.Application.Finance;

/// <summary>
/// Ob hinter einer Zahlung ein Vertrag stecken kann. <see cref="Never"/>: Kasse, Supermarkt, Tankstelle, Restaurant. <see cref="Unlikely"/>: Laden, der nur ausnahmsweise ein Abo verkauft.
/// <see cref="Open"/>: Empfänger unbekannt. <see cref="Likely"/>: Anbieter von Verträgen, oder der Zweck nennt einen.
/// </summary>
public enum ContractHint { Never, Unlikely, Open, Likely }

/// <summary>Beurteilt den Empfänger vor dem Rhythmus: Wer jeden Samstag tankt oder einkauft, hat keinen Vertrag. Feste Regeln.</summary>
public static class Contracts
{
    /// <summary>Wörter in Name oder Zweck, die einen Vertrag nennen, auch bei Läden.</summary>
    private static readonly string[] Words =
    [
        "ABO", "ABONNEMENT", "MITGLIEDSBEITRAG", "MITGLIEDSCHAFT", "MITGLIEDSNUMMER", "MITGLIED", "BEITRAG", "MONATSBEITRAG", "JAHRESBEITRAG", "VEREINSBEITRAG", "FOERDERBEITRAG", "KURSBEITRAG", "LEASING", "LEASINGRATE", "RATENZAHLUNG", "RATENKAUF", "MONATSRATE",
        "DAUERAUFTRAG", "DEUTSCHLANDTICKET", "JOBTICKET", "MONATSKARTE", "MONATSABO", "JAHRESABO", "SEMESTERTICKET", "BAHNCARD", "STELLPLATZ", "STELLPLATZMIETE", "GARAGENMIETE", "MIETE", "PATENSCHAFT", "HELLOFRESH", "MARLEY SPOON", "AMAZON PRIME", "PRIME VIDEO", "ADAC",
        "FITNESS", "FITNESSSTUDIO", "MCFIT", "FITX", "JOHN REED", "CLEVER FIT", "EASYFITNESS", "FITNESS FIRST", "FITSTAR", "FIT ONE", "BODYSTREET", "URBAN SPORTS", "WELLPASS", "SPORTVEREIN", "TENNISCLUB", "MUSIKSCHULE", "TANZSCHULE", "ALPENVEREIN",
        "SUBSCRIPTION", "MEMBERSHIP", "MONTHLY PASS", "INSTALLMENT", "LEASE", "RENT", "DUES", "GYM",
    ];

    /// <summary>Fahrkarten kann man abonnieren, Benzin und Parkplätze nicht.</summary>
    private static readonly string[] Transit = ["BVG", "MVG", "HVV", "KVB", "RMV", "VRR", "VVS", "RHEINBAHN", "HOCHBAHN", "DB VERTRIEB", "DEUTSCHE BAHN", "VERKEHRSGESELLSCHAFT", "VERKEHRSBETRIEBE", "VERKEHRSVERBUND", "VERKEHRSBETRIEB", "STADTMOBIL", "CARSHARING", "FINN AUTO", "FINN GMBH", "SWAPFIETS"];

    /// <param name="basis">Bloß eingeschätzte Einkäufe und Sonstiges sagen nichts über einen Vertrag.</param>
    public static ContractHint Of(Payment p, C category, CategoryBasis basis = CategoryBasis.Name)
    {
        if (basis == CategoryBasis.Likely && category is C.Shopping or C.Groceries or C.EatingOut or C.Other) category = C.Unknown;
        if (category == C.Cash) return ContractHint.Never;
        var text = $" {Merchants.Plain($"{Merchants.ReadableOf(p)} {p.Purpose}")} ";
        if (Has(text, Words)) return ContractHint.Likely;
        // Wer die Karte einsteckt, kauft ein. Nur Abos im Netz laufen über dieselbe Karte.
        if (Merchants.IsCard(p.Merchant, p.Purpose) && category is not (C.Digital or C.Insurance)) return ContractHint.Never;
        // Zigaretten, Essen und Taxi kauft man oft, aber nie auf Vertrag. Einen Lottoschein kann man abonnieren.
        if (Habits.Of(p) is { Key: not "gambling" }) return ContractHint.Never;
        return category switch
        {
            C.Groceries or C.EatingOut => ContractHint.Never,
            C.Transport => Has(text, Transit) || p.Code is "4111" or "4112" or "4131" ? ContractHint.Unlikely : ContractHint.Never,
            C.Shopping or C.Travel or C.Health or C.Leisure or C.Pets or C.Gifts or C.Other => ContractHint.Unlikely,
            // Möbel und Baumarkt sind auch „Wohnen“; Miete und Strom zahlt niemand mit der Karte.
            C.Housing when p.Card => ContractHint.Unlikely,
            C.Unknown => p.Card ? ContractHint.Unlikely : ContractHint.Open,
            _ => ContractHint.Likely,
        };
    }

    private static bool Has(string text, string[] words) => words.Any(w => text.Contains(w, StringComparison.Ordinal) && text.Contains($" {w} ", StringComparison.Ordinal));
}
