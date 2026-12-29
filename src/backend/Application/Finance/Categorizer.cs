using KryptoSteuer.Application.Banking;
using C = KryptoSteuer.Application.Finance.PaymentCategory;

namespace KryptoSteuer.Application.Finance;

/// <summary>Eigene Zuordnungen des Nutzers; sie gehen allem anderen vor.</summary>
/// <param name="Merchants">Kategorie je Laden (<see cref="Shop.Key"/>); ältere Regeln nennen noch <see cref="Finance.Merchants.KeyOf(Payment)"/>.</param>
/// <param name="Payments">Kategorie einzelner Zahlungen.</param>
public sealed record CategoryRules(IReadOnlyDictionary<string, C> Merchants, IReadOnlyDictionary<string, C> Payments)
{
    public static readonly CategoryRules Empty = new(new Dictionary<string, C>(), new Dictionary<string, C>());
}

/// <summary>
/// Ordnet Zahlungen zu, in dieser Reihenfolge: eigene Angabe zur Zahlung, eigene Regel zum Händler, eigene Überweisung, Branchencode, bekannter Name, sonst „nicht zugeordnet“.
/// Nur feste Regeln, damit sich jede Zuordnung erklären lässt.
/// </summary>
public static class Categorizer
{
    public static (C Category, CategoryBasis Basis) Of(Payment p, CategoryRules rules)
    {
        if (rules.Payments.TryGetValue(p.Id, out var one)) return (one, CategoryBasis.ThisPayment);
        if (Merchants.ShopOf(p) is { } shop && rules.Merchants.TryGetValue(shop.Key, out var all)) return (all, CategoryBasis.Merchant);
        if (Merchants.KeyOf(p) is { } key && rules.Merchants.TryGetValue(key, out all)) return (all, CategoryBasis.Merchant);
        if (p.Own) return (p.Saves ? C.Saving : C.Moved, CategoryBasis.Name);
        if (int.TryParse(p.Code, out var code) && OfCode(code) is { } byCode) return (byCode, CategoryBasis.MerchantCode);
        return OfName(p) is { } byName ? (byName, CategoryBasis.Name) : (C.Unknown, CategoryBasis.None);
    }

    /// <summary>
    /// Alle Zahlungen mit Kategorie. Ein Eingang auf dem Bankkonto ist eine Erstattung, wenn an denselben Händler auch bezahlt wurde, sonst eine Einnahme.
    /// </summary>
    public static IReadOnlyList<(Payment Payment, C Category, CategoryBasis Basis)> All(IReadOnlyList<Payment> payments, CategoryRules rules)
    {
        var found = payments.Select(p => (Payment: p, Of: Of(p, rules))).ToList();
        var shops = found.Where(f => f.Payment.Amount < 0 && IsSpending(f.Of.Category)).Select(f => (Shop: Merchants.ShopOf(f.Payment)?.Key, f.Of)).Where(f => f.Shop is not null)
            .GroupBy(f => f.Shop!).ToDictionary(g => g.Key, g => g.GroupBy(f => f.Of.Category).MaxBy(c => c.Count())!.Key);
        return [.. found.Select(f =>
        {
            var (p, (category, basis)) = f;
            if (p.Amount <= 0 || p.Card || p.Own || basis is CategoryBasis.ThisPayment or CategoryBasis.Merchant) return (p, category, basis);
            // Vom Broker zurück aufs Konto ist kein Einkommen. Der Zweck allein genügt nicht: „Zinsen Tagesgeld“ ist eins.
            if (Find(Names, Merchants.NameOf(p)) == C.Saving) return (p, C.Saving, CategoryBasis.Name);
            return Merchants.ShopOf(p) is { } at && shops.TryGetValue(at.Key, out var shop) ? (p, shop, basis) : (p, C.Income, CategoryBasis.Name);
        })];
    }

    public static bool IsSpending(C category) => category is not (C.Income or C.Moved or C.Saving);

    /// <summary>Geld, das dem Nutzer weiter gehört.</summary>
    public static bool IsKept(C category) => category is C.Moved or C.Saving;

    /// <summary>Name oder Zweck eines Bankumsatzes spricht fürs Sparen oder nennt einen Broker.</summary>
    public static bool HintsAtSaving(BankMoveDetails d) => OfName(PaymentOf(d)) == C.Saving;

    /// <summary>Einkauf, Miete, Bargeld und Ähnliches; solche Zahlungen gehen nie auf ein eigenes Konto.</summary>
    public static bool IsEveryday(BankMoveDetails d) => (d.Kind is { } kind && (kind.Contains("karte", StringComparison.OrdinalIgnoreCase) || kind.Contains("card", StringComparison.OrdinalIgnoreCase)))
        || Merchants.IsCard(d.Name, d.Purpose) || (OfName(PaymentOf(d)) is { } category && IsSpending(category));

    private static Payment PaymentOf(BankMoveDetails d) => new("", Guid.Empty, default, 0m) { Merchant = d.Name, Purpose = d.Purpose };

    /// <summary>Branchen nach ISO 18245; <c>null</c>, wenn der Code nichts Brauchbares sagt.</summary>
    private static C? OfCode(int code) => code switch
    {
        5411 or 5422 or 5441 or 5451 or 5462 or 5499 or 5300 or 5921 => C.Groceries,
        >= 5811 and <= 5814 => C.EatingOut,
        4111 or 4112 or 4121 or 4131 or 4784 or 4789 or 5541 or 5542 or 5552 or 7523 or 7512 or 7513 or 7519 or (>= 5511 and <= 5599) or (>= 7531 and <= 7549) => C.Transport,
        (>= 3000 and <= 3999) or 4411 or 4457 or 4511 or 4582 or 4722 or 4723 or 5309 or 7011 or 7012 or 7032 or 7033 => C.Travel,
        4900 or 6513 or 5200 or 5211 or 5231 or 5251 or 5261 or (>= 5712 and <= 5722) or 1520 or 1711 or 1731 or 1740 or 1750 or 1761 or 1771 or 7349 or 7342 or 7623 or 7641 => C.Housing,
        4812 or 4813 or 4814 or 4815 or 4816 or 4821 or 4899 or 5734 or 5968 or 7372 or 7375 or (>= 5815 and <= 5818) => C.Digital,
        5912 or 5975 or 5976 or 5977 or 4119 or 5122 or 5047 or 7230 or 7297 or 7298 or (>= 8011 and <= 8099) => C.Health,
        5192 or 5733 or 5735 or 5940 or 5941 or 5942 or 5945 or 5946 or 5970 or 5971 or 5972 or 5994 or (>= 7800 and <= 7999) or 7221 => C.Leisure,
        5960 or 6300 or 6381 or 6399 => C.Insurance,
        8351 or (>= 8211 and <= 8299) => C.Education,
        >= 9211 and <= 9399 => C.Government,
        6010 or 6011 => C.Cash,
        4829 or 6012 or 6050 or 6051 or 6211 or 6236 or 6529 or 6530 or 6532 or 6533 or 6534 or 6535 or 6536 or 6537 or 6538 or 6540 => C.Moved,
        5310 or 5311 or 5331 or 5399 or 5732 or (>= 5611 and <= 5699) or (>= 5931 and <= 5999) or (>= 5964 and <= 5969) or 5065 or 5094 or 5137 or 5139 => C.Shopping,
        >= 700 and <= 9999 => C.Other,
        _ => null,
    };

    /// <summary>Bekannte Namen für Bankumsätze, die keinen Branchencode haben. Es zählt nur ein ganzes Wort oder eine ganze Wortfolge.</summary>
    private static readonly (C Category, string[] Names)[] Names =
    [
        (C.Groceries, ["REWE", "EDEKA", "LIDL", "ALDI", "KAUFLAND", "PENNY", "NETTO", "NORMA", "TEGUT", "GLOBUS", "HIT MARKT", "DENNS", "ALNATURA", "BIO COMPANY", "FLINK", "PICNIC", "GORILLAS", "METRO"]),
        (C.EatingOut, ["MCDONALDS", "MC DONALDS", "BURGER KING", "SUBWAY", "STARBUCKS", "LIEFERANDO", "WOLT", "UBER EATS", "VAPIANO", "KFC", "DOMINOS", "LOSTERIA", "NORDSEE"]),
        (C.Transport, ["DB VERTRIEB", "DEUTSCHE BAHN", "ARAL", "SHELL", "ESSO", "JET TANKSTELLE", "TOTALENERGIES", "TOTAL ENERGIES", "AGIP", "ENBW MOBILITY", "ADAC", "FREE NOW", "UBER", "BOLT", "TIER", "LIME", "FLIXBUS", "FLIXTRAIN", "BVG", "MVG", "HVV", "KVB", "RMV", "VRR", "VVS", "MILES", "SHARE NOW", "SIXT"]),
        (C.Travel, ["BOOKING COM", "AIRBNB", "LUFTHANSA", "EUROWINGS", "RYANAIR", "EASYJET", "CONDOR", "EXPEDIA", "TUI", "HOTEL", "HOSTEL"]),
        (C.Digital, ["NETFLIX", "SPOTIFY", "DISNEY", "DAZN", "SKY DEUTSCHLAND", "WOW TV", "AMAZON PRIME", "AUDIBLE", "YOUTUBE", "GOOGLE", "APPLE COM", "ITUNES", "MICROSOFT", "ADOBE", "OPENAI", "ANTHROPIC", "TELEKOM", "VODAFONE", "O2", "TELEFONICA", "1 1", "1UND1", "CONGSTAR", "FREENET", "DRILLISCH", "WINSIM", "ALDI TALK", "PLAYSTATION", "STEAM", "NINTENDO", "DROPBOX", "GITHUB"]),
        (C.Shopping, ["AMAZON", "AMZN", "ZALANDO", "EBAY", "OTTO", "H M", "ABOUT YOU", "MEDIAMARKT", "MEDIA MARKT", "SATURN", "DECATHLON", "PRIMARK", "C A", "TK MAXX", "SHEIN", "TEMU", "KLEINANZEIGEN", "ACTION", "TEDI"]),
        (C.Housing, ["IKEA", "OBI", "BAUHAUS", "HORNBACH", "TOOM", "HAGEBAU", "VONOVIA", "DEUTSCHE WOHNEN", "HAUSVERWALTUNG", "WOHNUNGSBAU", "STADTWERKE", "VATTENFALL", "EON", "E ON", "ENBW", "LICHTBLICK", "OCTOPUS ENERGY", "RUNDFUNK ARD ZDF", "BEITRAGSSERVICE", "GEZ"]),
        (C.Health, ["APOTHEKE", "DM DROGERIE", "DM DROGERIEMARKT", "ROSSMANN", "MUELLER DROGERIE", "ZAHNARZT", "PRAXIS", "OPTIK", "FIELMANN", "APOLLO OPTIK", "FRISEUR"]),
        (C.Leisure, ["EVENTIM", "TICKETMASTER", "KINO", "CINEMAXX", "CINESTAR", "UCI KINOWELT", "MCFIT", "FITX", "FITNESS", "URBAN SPORTS", "WELLPASS", "JOHN REED", "THALIA"]),
        (C.Insurance, ["ALLIANZ", "HUK COBURG", "HUK24", "ERGO", "AXA", "GENERALI", "COSMOSDIREKT", "DEVK", "LVM", "GOTHAER", "SIGNAL IDUNA", "DEBEKA", "VERSICHERUNG", "VERSICHERUNGEN", "ARAG", "HANSEMERKUR", "HANNOVERSCHE", "TECHNIKER KRANKENKASSE", "AOK", "BARMER", "DAK"]),
        (C.Government, ["FINANZAMT", "BUNDESKASSE", "LANDESKASSE", "STADTKASSE", "HAUPTZOLLAMT", "KRAFTFAHRT BUNDESAMT"]),
        (C.Saving, ["TRADE REPUBLIC", "SCALABLE", "COINBASE", "BITPANDA", "BITVAVO", "BITGET", "BYBIT", "KRAKEN", "BINANCE", "FLATEX", "COMDIRECT DEPOT"]),
    ];

    /// <summary>Wörter im Verwendungszweck; sie zählen nur, wenn der Name nichts verrät.</summary>
    private static readonly (C Category, string[] Names)[] Purposes =
    [
        (C.Housing, ["MIETE", "WARMMIETE", "KALTMIETE", "NEBENKOSTEN", "HAUSGELD", "STROM", "ABSCHLAG GAS"]),
        (C.Insurance, ["VERSICHERUNG", "VERSICHERUNGSBEITRAG"]),
        (C.Cash, ["BARGELDAUSZAHLUNG", "GELDAUTOMAT", "GA NR", "BARGELD"]),
        (C.Education, ["KITA", "SCHULGELD", "SEMESTERBEITRAG", "STUDIENBEITRAG"]),
        (C.Digital, ["MOBILFUNK", "INTERNET", "FESTNETZ"]),
        (C.Saving, ["SPAREN", "SPARPLAN", "SPARRATE", "SPARBUCH", "SPARKONTO", "SPARZIEL", "TAGESGELD", "TAGESGELDKONTO", "FESTGELD", "RUECKLAGE", "RUECKLAGEN", "NOTGROSCHEN", "BAUSPAREN", "BAUSPARVERTRAG", "BAUSPARKASSE", "WERTPAPIERSPARPLAN", "ETF SPARPLAN", "DEPOT", "GELDANLAGE"]),
    ];

    private static C? OfName(Payment p) => Find(Names, Merchants.NameOf(p)) ?? Find(Purposes, p.Purpose) ?? Find(Purposes, p.Merchant);

    private static C? Find((C Category, string[] Names)[] table, string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var plain = $" {Merchants.Plain(text)} ";
        // Der längste Treffer sagt am meisten: „UBER EATS“ vor „UBER“.
        return table.SelectMany(t => t.Names.Where(n => plain.Contains($" {n} ", StringComparison.Ordinal)).Select(n => (n.Length, Category: (C?)t.Category))).OrderByDescending(x => x.Length).FirstOrDefault().Category;
    }
}
