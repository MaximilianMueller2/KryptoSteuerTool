using System.Text.RegularExpressions;
using KryptoSteuer.Application.Banking;
using C = KryptoSteuer.Application.Finance.PaymentCategory;

namespace KryptoSteuer.Application.Finance;

/// <summary>Eigene Zuordnungen des Nutzers; sie gehen allem anderen vor.</summary>
/// <param name="Merchants">Kategorie je Laden (<see cref="Shop.Key"/>); ältere Regeln nennen noch <see cref="Finance.Merchants.KeyOf(Payment)"/>.</param>
/// <param name="Payments">Kategorie einzelner Zahlungen.</param>
/// <param name="Names">Eigene Namen je Laden oder Zahlung, für Kürzel, die niemand versteht.</param>
public sealed record CategoryRules(IReadOnlyDictionary<string, C> Merchants, IReadOnlyDictionary<string, C> Payments, IReadOnlyDictionary<string, string>? Names = null)
{
    /// <summary>Was eine KI zu Läden gesagt hat, die sonst niemand erkennt (<see cref="ShopSorting"/>); <see cref="C.Unknown"/>: gefragt, aber sie kannte ihn nicht. Zählt nur, wo keine feste Regel greift.</summary>
    public IReadOnlyDictionary<string, C>? Sorted { get; init; }

    /// <summary>Ob es Regeln für gleiche Beträge an denselben Menschen gibt (<see cref="People.SeriesKey"/>).</summary>
    internal bool HasSeries => Merchants.Keys.Any(k => k.Contains('='));

    public static readonly CategoryRules Empty = new(new Dictionary<string, C>(), new Dictionary<string, C>());
}

/// <summary>
/// Ordnet Zahlungen zu, in dieser Reihenfolge: eigene Angabe zur Zahlung, eigene Regel zum Händler, eigene Überweisung, Branchencode, bekannter Name oder Marke, auf Wunsch die Antwort einer KI, sonst „nicht zugeordnet“.
/// Die Rechnung selbst besteht nur aus festen Regeln, damit sich jede Zuordnung erklären lässt.
/// </summary>
public static partial class Categorizer
{
    public static (C Category, CategoryBasis Basis) Of(Payment p, CategoryRules rules)
    {
        if (rules.Payments.TryGetValue(p.Id, out var one)) return (one, CategoryBasis.ThisPayment);
        if (p is { Card: false, Amount: < 0 } && rules.HasSeries && Merchants.ShopOf(p) is { } person && rules.Merchants.TryGetValue(People.SeriesKey(person.Key, p.Amount), out var same)) return (same, CategoryBasis.Merchant);
        if (Merchants.ShopOf(p) is { } shop && rules.Merchants.TryGetValue(shop.Key, out var all)) return (all, CategoryBasis.Merchant);
        if (Merchants.KeyOf(p) is { } key && rules.Merchants.TryGetValue(key, out all)) return (all, CategoryBasis.Merchant);
        if (p.Own) return (C.Moved, CategoryBasis.Name);
        if (int.TryParse(p.Code, out var code) && OfCode(code) is { } byCode) return (byCode, CategoryBasis.MerchantCode);
        if (OfName(p) is { } byName) return (byName, CategoryBasis.Name);
        return rules.Sorted is { Count: > 0 } sorted && Merchants.ShopOf(p) is { } unknown && sorted.TryGetValue(unknown.Key, out var guess) && guess != C.Unknown ? (guess, CategoryBasis.Ai) : (C.Unknown, CategoryBasis.None);
    }

    /// <summary>
    /// Alle Zahlungen mit Kategorie. Ein Eingang auf dem Bankkonto ist eine Erstattung, wenn an denselben Händler auch bezahlt wurde, sonst eine Einnahme.
    /// </summary>
    public static IReadOnlyList<(Payment Payment, C Category, CategoryBasis Basis)> All(IReadOnlyList<Payment> payments, CategoryRules rules)
    {
        var found = payments.Select(p => (Payment: p, Of: Of(p, rules))).ToList();
        // Zurück kommt nie mehr, als dort bezahlt wurde. Wer im Supermarkt arbeitet und einkauft, bekommt Lohn und keine Erstattung.
        var (paid, got) = (new Dictionary<string, decimal>(), new Dictionary<string, decimal>());
        foreach (var (p, _) in found.Where(f => f.Payment is { Own: false, Card: false }))
            if (Merchants.ShopOf(p)?.Key is { } at) (p.Amount < 0 ? paid : got)[at] = (p.Amount < 0 ? paid : got).GetValueOrDefault(at) + Math.Abs(p.Amount);
        var shops = found.Where(f => f.Payment.Amount < 0 && IsSpending(f.Of.Category)).Select(f => (Shop: Merchants.ShopOf(f.Payment)?.Key, f.Of)).Where(f => f.Shop is not null)
            .GroupBy(f => f.Shop!).ToDictionary(g => g.Key, g => g.GroupBy(f => f.Of.Category).MaxBy(c => c.Count())!.Key);
        return [.. found.Select(f =>
        {
            var (p, (category, basis)) = f;
            if (p.Amount <= 0 || p.Card || p.Own || basis is CategoryBasis.ThisPayment or CategoryBasis.Merchant) return (p, category, basis);
            // Vom Broker zurück aufs Konto ist kein Einkommen. Der Zweck allein genügt nicht: „Zinsen Tagesgeld“ ist eins.
            if (Names.Find(Merchants.NameOf(p)) == C.Saving) return (p, C.Saving, CategoryBasis.Name);
            return Merchants.ShopOf(p) is { } at && shops.TryGetValue(at.Key, out var shop) && got.GetValueOrDefault(at.Key) <= paid.GetValueOrDefault(at.Key) && !MainAccount.IsWage(p) ? (p, shop, basis) : (p, C.Income, CategoryBasis.Name);
        })];
    }

    public static bool IsSpending(C category) => category is not (C.Income or C.Moved or C.Saving or C.Borrowed);

    /// <summary>Geld, das dem Nutzer weiter gehört.</summary>
    public static bool IsKept(C category) => category is C.Moved or C.Saving;

    /// <returns>Saving: Name oder Zweck spricht fürs Sparen oder nennt einen Broker. Everyday: Einkauf, Miete, Bargeld und Ähnliches; solche Zahlungen gehen nie auf ein eigenes Konto.</returns>
    internal static (bool Saving, bool Everyday) HintsOf(BankMoveDetails d, NameBook names)
    {
        var category = OfName(new("", Guid.Empty, default, 0m) { Merchant = d.Name, Purpose = d.Purpose, Book = names });
        if (category == C.Saving) return (true, false);
        return (false, (category is { } known && IsSpending(known)) || Merchants.IsCard(d.Name, d.Purpose)
            || (d.Kind is { } kind && (kind.Contains("karte", StringComparison.OrdinalIgnoreCase) || kind.Contains("card", StringComparison.OrdinalIgnoreCase))));
    }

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
    private static readonly NameTable Names = new(
    [
        (C.Groceries, ["REWE", "EDEKA", "LIDL", "ALDI", "KAUFLAND", "PENNY", "NETTO", "NORMA", "TEGUT", "GLOBUS", "HIT MARKT", "DENNS", "ALNATURA", "BIO COMPANY", "FLINK", "PICNIC", "GORILLAS", "METRO", "BAECKEREI", "KONDITOREI", "METZGEREI", "FLEISCHEREI", "HOFLADEN", "GETRAENKEMARKT", "SUPERMARKT", "HELLOFRESH", "KNUSPR", "GEFRO"]),
        (C.EatingOut, ["MCDONALDS", "MC DONALDS", "BURGER KING", "SUBWAY", "STARBUCKS", "LIEFERANDO", "WOLT", "UBER EATS", "VAPIANO", "KFC", "DOMINOS", "LOSTERIA", "NORDSEE", "RESTAURANT", "RISTORANTE", "PIZZERIA", "GASTHOF", "GASTHAUS", "BRAUHAUS", "BIERGARTEN", "GASTRO", "IMBISS", "KANTINE", "CAFE", "EISCAFE", "DOENER", "KEBAP", "KEBAB", "SUSHI", "BAECKEREI"]),
        (C.Transport, ["DB VERTRIEB", "DB FERNVERKEHR", "DB REGIO", "HAMBURGER HOCHBAHN", "RHEINBAHN", "STADTMOBIL", "EASYPARK", "PARKSTER", "PAYBYPHONE", "APCOA", "CONTIPARK", "Q PARK", "SHARE NOW", "MILES MOBILITY", "NEXTBIKE", "BLABLACAR", "TUEV", "AUTOHAUS", "KFZ WERKSTATT", "FAHRSCHULE", "DEUTSCHLANDTICKET", "DEUTSCHE BAHN", "ARAL", "SHELL", "ESSO", "JET TANKSTELLE", "TOTALENERGIES", "TOTAL ENERGIES", "AGIP", "ENBW MOBILITY", "ADAC", "FREE NOW", "UBER", "BOLT", "TIER", "LIME", "FLIXBUS", "FLIXTRAIN", "BVG", "MVG", "HVV", "KVB", "RMV", "VRR", "VVS", "MILES", "SHARE NOW", "SIXT", "OMV", "TANKSTELLE", "PARKEN", "PARKHAUS", "TIEFGARAGE", "EASYPARK", "VERKEHRSGESELLSCHAFT", "VERKEHRSBETRIEBE", "VERKEHRSVERBUND"]),
        (C.Travel, ["BOOKING COM", "AIRBNB", "LUFTHANSA", "EUROWINGS", "RYANAIR", "EASYJET", "CONDOR", "EXPEDIA", "TUI", "HOTEL", "HOSTEL", "REISEBUERO", "FERIENWOHNUNG", "CAMPINGPLATZ", "JUGENDHERBERGE", "FLIGHTRIGHT", "OPODO", "HOLIDAYCHECK", "TRIVAGO", "INTERRAIL"]),
        (C.Digital, ["NETFLIX", "DEEZER", "TIDAL", "PARAMOUNT", "CRUNCHYROLL", "JOYN", "RTL PLUS", "MAGENTATV", "CONGSTAR", "WINSIM", "DRILLISCH", "KLARMOBIL", "ALDI TALK", "LIDL CONNECT", "TCHIBO MOBIL", "IONOS", "STRATO", "HETZNER", "NETCUP", "GODADDY", "NAMECHEAP", "CLOUDFLARE", "GITHUB", "DROPBOX", "CANVA", "NOTION", "NORDVPN", "DUOLINGO", "LINKEDIN", "SPOTIFY", "DISNEY", "DAZN", "SKY DEUTSCHLAND", "WOW TV", "AMAZON PRIME", "AUDIBLE", "YOUTUBE", "GOOGLE", "APPLE COM", "ITUNES", "MICROSOFT", "ADOBE", "OPENAI", "ANTHROPIC", "TELEKOM", "VODAFONE", "O2", "TELEFONICA", "1 1", "1UND1", "CONGSTAR", "FREENET", "DRILLISCH", "WINSIM", "ALDI TALK", "PLAYSTATION", "STEAM", "NINTENDO", "DROPBOX", "GITHUB"]),
        (C.Shopping, ["AMAZON", "JUWELIER", "JUWELIERE", "ETSY", "VINTED", "ALIEXPRESS", "NOTEBOOKSBILLIGER", "ALTERNATE", "REBUY", "MOMOX", "MEDIMOPS", "BAUR VERSAND", "ASOS", "BESTSECRET", "GALAXUS", "BUTTINETTE", "AMZN", "ZALANDO", "EBAY", "OTTO", "H M", "ABOUT YOU", "MEDIAMARKT", "MEDIA MARKT", "SATURN", "DECATHLON", "PRIMARK", "C A", "TK MAXX", "SHEIN", "TEMU", "KLEINANZEIGEN", "ACTION", "TEDI", "BREUNINGER", "SEPHORA", "FLACONI", "PARFUEMERIE", "BLUMEN"]),
        (C.Housing, ["IKEA", "MOEBELHAUS", "BAUMARKT", "GARTENCENTER", "GAERTNEREI", "BLUMEN", "SCHORNSTEINFEGER", "SCHLUESSELDIENST", "WOHNUNGSGENOSSENSCHAFT", "WOHNBAU", "HAUSVERWALTUNGS", "WESTWING", "WAYFAIR", "EWE", "MAINOVA", "RHEINENERGIE", "ENERCITY", "YELLO", "EPRIMO", "LEKKER ENERGIE", "POLARSTERN", "NATURSTROM", "TIBBER", "OSTROM", "ENTEGA", "MVV ENERGIE", "SUEWAG", "BADENOVA", "OBI", "BAUHAUS", "HORNBACH", "TOOM", "HAGEBAU", "VONOVIA", "DEUTSCHE WOHNEN", "HAUSVERWALTUNG", "WOHNUNGSBAU", "STADTWERKE", "VATTENFALL", "EON", "E ON", "ENBW", "LICHTBLICK", "OCTOPUS ENERGY", "RUNDFUNK ARD ZDF", "BEITRAGSSERVICE", "GEZ"]),
        (C.Health, ["APOTHEKE", "DOCMORRIS", "SHOP APOTHEKE", "MEDPEX", "PHYSIOTHERAPIE", "SANITAETSHAUS", "KRANKENHAUS", "KLINIK", "KLINIKUM", "KIEFERORTHOPAEDIE", "PVS", "KOSMETIKSTUDIO", "NAGELSTUDIO", "BARBERSHOP", "DROGERIE", "DM DROGERIE", "DM DROGERIEMARKT", "ROSSMANN", "MUELLER DROGERIE", "MUELLER SAGT DANKE", "ZAHNARZT", "PRAXIS", "OPTIK", "FIELMANN", "APOLLO OPTIK", "FRISEUR"]),
        (C.Leisure, ["EVENTIM", "TICKETMASTER", "KINO", "CINEMAXX", "CINESTAR", "UCI KINOWELT", "CINEPLEX", "KINOPOLIS", "THERME", "FREIZEITPARK", "EUROPA PARK", "PHANTASIALAND", "LEGOLAND", "SPIELBANK", "SCHWIMMBAD", "MUSEUM", "THEATER", "MCFIT", "FITX", "FITNESS", "URBAN SPORTS", "WELLPASS", "JOHN REED", "THALIA"]),
        (C.Insurance, ["ALLIANZ", "HUK COBURG", "HUK24", "ERGO", "AXA", "GENERALI", "COSMOSDIREKT", "DEVK", "LVM", "GOTHAER", "SIGNAL IDUNA", "DEBEKA", "VERSICHERUNG", "VERSICHERUNGEN", "ARAG", "HANSEMERKUR", "HANNOVERSCHE", "TECHNIKER KRANKENKASSE", "AOK", "BARMER", "DAK"]),
        (C.Government, ["FINANZAMT", "STADTVERWALTUNG", "GEMEINDEKASSE", "KREISKASSE", "LANDRATSAMT", "JUSTIZKASSE", "LANDESJUSTIZKASSE", "BUNDESZENTRALAMT", "BUERGERAMT", "GERICHTSKASSE", "BUNDESKASSE", "LANDESKASSE", "STADTKASSE", "HAUPTZOLLAMT", "KRAFTFAHRT BUNDESAMT"]),
        (C.Education, ["VOLKSHOCHSCHULE", "UNIVERSITAET", "HOCHSCHULE", "STUDIERENDENWERK", "STUDENTENWERK", "KINDERGARTEN", "KINDERTAGESSTAETTE", "MUSIKSCHULE", "UDEMY", "COURSERA", "BABBEL"]),
        (C.Gifts, ["UNICEF", "WWF", "GREENPEACE", "BROT FUER DIE WELT", "AERZTE OHNE GRENZEN", "AKTION DEUTSCHLAND HILFT", "AKTION MENSCH", "SOS KINDERDORF", "SOS KINDERDOERFER", "MISEREOR", "PLAN INTERNATIONAL", "WELTHUNGERHILFE", "WIKIMEDIA", "BETTERPLACE", "GOFUNDME", "AMNESTY INTERNATIONAL"]),
        (C.Loans, ["SANTANDER CONSUMER", "CONSORS FINANZ", "TEAMBANK", "EASYCREDIT", "CREDITPLUS", "AUXMONEY", "SMAVA", "SWK BANK", "BANK11"]),
        (C.Pets, ["FRESSNAPF", "ZOOPLUS", "FUTTERHAUS", "DAS FUTTERHAUS", "ZOOROYAL", "TIERARZT", "TIERARZTPRAXIS", "TIERAERZTIN", "TIERAERZTLICHE", "TIERKLINIK", "KLEINTIERPRAXIS", "HUNDESCHULE", "HUNDESALON"]),
        (C.Saving, ["TRADE REPUBLIC", "SCALABLE", "COINBASE", "BITPANDA", "BITVAVO", "BITGET", "BYBIT", "KRAKEN", "BINANCE", "FLATEX", "COMDIRECT DEPOT"]),
    ]);

    /// <summary>Wörter im Verwendungszweck; sie zählen nur, wenn der Name nichts verrät.</summary>
    private static readonly NameTable Purposes = new(
    [
        (C.Housing, ["MIETE", "WARMMIETE", "KALTMIETE", "NEBENKOSTEN", "HAUSGELD", "STROM", "ABSCHLAG GAS"]),
        (C.Insurance, ["VERSICHERUNG", "VERSICHERUNGSBEITRAG"]),
        (C.Cash, ["BARGELDAUSZAHLUNG", "GELDAUTOMAT", "GA NR", "BARGELD"]),
        (C.Education, ["KITA", "SCHULGELD", "SEMESTERBEITRAG", "STUDIENBEITRAG"]),
        (C.Leisure, ["FITNESS", "FITNESSSTUDIO"]),
        (C.Government, ["GRUNDSTEUER", "KFZ STEUER", "HUNDESTEUER", "BUSSGELD", "VERWARNUNGSGELD", "EINKOMMENSTEUER"]),
        (C.Gifts, ["SPENDE", "GESCHENK", "GEBURTSTAGSGESCHENK"]),
        (C.Loans, ["KREDITRATE", "RATENKREDIT", "DARLEHEN", "DARLEHENSRATE", "TILGUNG", "KONTOFUEHRUNG", "KONTOFUEHRUNGSGEBUEHR", "KONTOFUEHRUNGSENTGELT", "ENTGELTABSCHLUSS", "SOLLZINSEN", "DISPOZINSEN", "KARTENENTGELT"]),
        (C.Digital, ["MOBILFUNK", "INTERNET", "FESTNETZ"]),
        (C.Saving, ["SPAREN", "SPARPLAN", "SPARRATE", "SPARBUCH", "SPARKONTO", "SPARZIEL", "TAGESGELD", "TAGESGELDKONTO", "FESTGELD", "RUECKLAGE", "RUECKLAGEN", "NOTGROSCHEN", "BAUSPAREN", "BAUSPARVERTRAG", "BAUSPARKASSE", "WERTPAPIERSPARPLAN", "ETF SPARPLAN", "DEPOT", "GELDANLAGE"]),
    ]);

    private static C? OfName(Payment p)
    {
        var name = Merchants.ReadableOf(p);
        return OfNameOnly(p, name) ?? Purposes.Find(p.Purpose) ?? Purposes.Find(p.Merchant) ?? (name is not null && Office().IsMatch(Merchants.Plain(name)) ? C.Government : null);
    }

    private static C? OfNameOnly(Payment p, string? name) => Names.Find(name) ?? (p.Merchant is { } m && CashMachine().IsMatch(m) ? C.Cash : (C?)null) ?? BrandOf(p) ?? TradeOf(p, name) ?? (name is null ? null : Club().IsMatch(Merchants.Plain(name)) ? C.Leisure : CutOff.Find(p));

    /// <summary>Ob der Name allein schon sagt, wofür bezahlt wurde.</summary>
    internal static bool KnowsName(Payment p) => OfNameOnly(p, Merchants.ReadableOf(p)) is not null;

    /// <summary>Sportvereine und ihre Gesellschaften beginnen mit ihrem Kürzel; kein Nachname tut das.</summary>
    [GeneratedRegex(@"^(1 )?(EHC|ERC|ESV|ESC|HC|FC|SC|SV|TSV|TUS|TSG|TSC|VFB|VFL|VFR|SSV|SPVGG|SPVG|FSV|BSC|BVB|HSV|ASV|DJK|TC|RSV|PSV|MTV|ATSV|SPIELVEREINIGUNG|TURNVEREIN|SPORTCLUB|SKICLUB|TENNISCLUB|FUSSBALLCLUB)( \d+)? \w{3,}", RegexOptions.CultureInvariant)]
    private static partial Regex Club();

    [GeneratedRegex(@"^(STADT|GEMEINDE|MARKTGEMEINDE|SAMTGEMEINDE|VERBANDSGEMEINDE|LANDKREIS|KREISVERWALTUNG|KREISSTADT|LANDESHAUPTSTADT|HANSESTADT|BEZIRKSAMT|MAGISTRAT|LANDESAMT|BUNDESAMT) \w{3,}", RegexOptions.CultureInvariant)]
    private static partial Regex Office();

    /// <summary>Banken schneiden lange Namen ab: „Muster Stadtverkehrsgesellsc“. Das letzte Wort zählt dann, wenn nur eine Kategorie dazu passt.</summary>
    private static class CutOff
    {
        /// <summary>Kürzer ist kein abgeschnittener Name, und weniger Buchstaben verraten kein Wort.</summary>
        private const int LeastName = 20, LeastStart = 8;
        private static readonly Lazy<(string Word, C Category)[]> Known = new(() =>
            [.. Names.Single.Concat(TradeWords.Single).Concat(Umlauts.Endings).Where(w => w.Word.Length > LeastStart).Distinct()]);

        public static C? Find(Payment p)
        {
            if (p.Merchant is not { Length: >= LeastName } merchant || merchant.Contains('/')) return null;
            var plain = Merchants.Plain(merchant);
            var last = plain[(plain.LastIndexOf(' ') + 1)..];
            for (var start = 0; start <= last.Length - LeastStart; start++)
            {
                var found = Known.Value.Where(k => k.Word.AsSpan().StartsWith(last.AsSpan(start), StringComparison.Ordinal)).Select(k => k.Category).Distinct().ToList();
                if (found.Count > 0) return found.Count == 1 ? found[0] : null;
            }

            return null;
        }
    }

    private static C? BrandOf(Payment p) => p.Names.Brand is { } key ? Brands.Find(key, Merchants.IsBusiness(p)) : null;

    /// <summary>Was der Name über das Geschäft sagt: „Dorfbäckerei“ immer, ein kurzes Wort wie „Bar“ nur, wenn sicher kein Mensch dahintersteht.</summary>
    private static C? TradeOf(Payment p, string? name)
    {
        if (name is null) return null;
        var business = Merchants.IsBusiness(p);
        // Geld von der fremden Bank: Der Automat gibt nur Scheine aus.
        if (Merchants.IsCard(p.Merchant, p.Purpose) && p.Amount % 10 == 0 && Bank().IsMatch(Merchants.Plain(name))) return C.Cash;
        return (business ? TradeWords.Find(Merchants.ShopOf(p)?.Name) : null) ?? Umlauts.StemOf(name);
    }

    /// <summary>Wörter aller Listen, um unleserliche Umlaute zu ergänzen.</summary>
    internal static IEnumerable<string> Words => Names.Words.Concat(TradeWords.Words);

    /// <summary>Wörter, die das Geschäft nennen. Manche sind auch Nachnamen, deshalb gelten sie nur bei Unternehmen.</summary>
    private static readonly NameTable TradeWords = new(
    [
        (C.Groceries, ["LEBENSMITTEL", "FRISCHMARKT", "FRISCHEMARKT", "VERBRAUCHERMARKT", "EINKAUFSMARKT", "NAHVERSORGER", "EINKAUFSZENTRUM", "EKZ", "DORFLADEN", "BIOLADEN", "BIOMARKT", "NATURKOST", "REFORMHAUS", "FEINKOST", "DELIKATESSEN", "OBST", "GEMUESE", "KAESE", "WURST", "METZGER", "FLEISCHER", "FISCH", "BACKSTUBE", "BACKSHOP", "BACKHAUS", "BAECKER", "BROT", "KONDITOR", "GETRAENKE", "GETRAENKEHANDEL", "WEINHANDLUNG", "WEINHANDEL", "WEINE", "VINOTHEK", "SPIRITUOSEN", "MINIMARKT", "ASIAMARKT", "ASIA MARKT", "WOCHENMARKT", "SUESSWAREN", "SUPERMARKET", "GROCERY", "GROCERIES", "FOODS", "FOOD MART", "BAKERY", "BUTCHER", "LIQUOR", "SUPERMERCADO", "SUPERMARCHE", "BOULANGERIE", "PANADERIA"]),
        (C.EatingOut, ["BISTRO", "GRILL", "BAR", "PUB", "KNEIPE", "LOUNGE", "TAVERNE", "TAVERNA", "TRATTORIA", "OSTERIA", "WIRTSHAUS", "WIRTSCHAFT", "GASTSTAETTE", "GASTWIRTSCHAFT", "WEINSTUBE", "BURGER", "PIZZA", "PASTA", "RAMEN", "POKE", "BOWL", "WOK", "CAFETERIA", "CAFFE", "COFFEE", "KAFFEE", "KAFFEEROESTEREI", "KAFFEEHAUS", "EISDIELE", "EISMANUFAKTUR", "GELATO", "GELATERIA", "MENSA", "CATERING", "STEAKHOUSE", "BRAUEREI", "BRAEUSTUBE", "BRAEU", "DINER", "FOODTRUCK", "SNACK", "KITCHEN", "CANTINA", "CREPERIE", "PATISSERIE", "RESTAURANTE", "RISTORANTE", "TAQUERIA", "TEA HOUSE", "STEAK"]),
        (C.Transport, ["TANK", "TANKEN", "TANKHOF", "TANKCENTER", "AUTOHOF", "RASTHOF", "RASTSTAETTE", "RASTANLAGE", "WASCHPARK", "WASCHANLAGE", "WASCHSTRASSE", "CARWASH", "CAR WASH", "PARKPLATZ", "PARKGARAGE", "PARKSCHEIN", "PARKSCHEINAUTOMAT", "PARKRAUM", "PARKING", "TS", "SB TANKSTELLE", "REIFEN", "REIFENSERVICE", "REIFENHANDEL", "KFZ", "KFZ SERVICE", "AUTOTEILE", "AUTOSERVICE", "AUTOREPARATUR", "VERKEHRSBETRIEB", "NAHVERKEHR", "TAXI", "TAXIBETRIEB", "FAEHRE", "FAHRRAD", "FAHRRADLADEN", "ZWEIRAD", "LADESTATION", "CHARGING", "GAS STATION", "FUEL", "PETROL", "PETROLEUM", "SERVICE STATION", "TANKSTATION", "STATION SERVICE", "GASOLINERA", "TRANSIT", "METRO", "RAILWAY"]),
        (C.Travel, ["PENSION", "CAMPING", "FLUGHAFEN", "AIRPORT", "RESORT", "FERIENPARK", "FERIENWOHNUNGEN", "APARTMENTS", "REISEN", "MOTEL", "HOSTEL", "INN", "AIRLINES"]),
        (C.Leisure, ["KIOSK", "LOTTO", "TABAK", "TABAKWAREN", "BERGBAHN", "BERGBAHNEN", "SEILBAHN", "SKIPASS", "SKISCHULE", "GOLF", "GOLFCLUB", "BOWLING", "MINIGOLF", "ZOO", "TIERPARK", "FREIBAD", "HALLENBAD", "SAUNA", "THERMEN", "KLETTERHALLE", "BOULDERHALLE", "BUCHHANDLUNG", "BUECHER", "BUCHLADEN", "SPIELWAREN", "FESTIVAL", "TICKETS", "KULTURZENTRUM", "KONZERTHAUS", "SPORTVEREIN", "MUSIKVEREIN", "EISHOCKEY", "HOCKEY", "HANDBALL", "BASKETBALL", "EISSTADION", "STADION", "ARENA", "TENNISCLUB", "YOGA", "TANZSCHULE", "SPORTPARK", "VERANSTALTUNGS", "GYM"]),
        (C.Shopping, ["MODEHAUS", "MODEN", "FASHION", "SCHUHE", "SCHUHHAUS", "BOUTIQUE", "KAUFHAUS", "TEXTILIEN", "GESCHENKE", "SCHREIBWAREN", "ELEKTRONIK", "UHREN", "SCHMUCK", "SECONDHAND", "OUTLET", "SOUVENIR", "SOUVENIRS", "DEPOT", "STORE", "SHOPPING", "SHOPPINGCENTER", "ELEKTROGERAETE", "HAUSHALTSGERAETE"]),
        (C.Housing, ["MOEBEL", "KUECHEN", "KUECHENSTUDIO", "BAUSTOFFE", "EISENWAREN", "HAUSHALTSWAREN", "FLORISTIK", "PFLANZEN", "REINIGUNG", "TEXTILREINIGUNG", "WAESCHEREI", "WASCHSALON", "SCHREINEREI", "WERTSTOFFHOF"]),
        (C.Health, ["SALON", "HAIR", "HAIRSTYLING", "FRISEURE", "FRISEURSALON", "FRISOER", "COIFFEUR", "BARBER", "KOSMETIK", "BEAUTY", "NAILS", "MASSAGE", "PHYSIO", "ARZTPRAXIS", "ZAHNARZTPRAXIS", "GEMEINSCHAFTSPRAXIS", "HOERAKUSTIK", "HOERGERAETE", "OPTIKER", "AUGENOPTIK", "BRILLEN", "TATTOO", "PHARMACY", "PHARMACIE", "FARMACIA", "APOTEK", "DENTAL", "CLINIC"]),
        (C.Pets, ["ZOOFACHMARKT", "TIERBEDARF", "TIERNAHRUNG", "TIERFUTTER"]),
    ]);

    [GeneratedRegex(@"\b(SPARKASSE|VOLKSBANK|RAIFFEISENBANK|VR BANK|SPARDA BANK|COMMERZBANK|DEUTSCHE BANK|POSTBANK|REISEBANK|EURONET|CARDTRONICS)\b", RegexOptions.CultureInvariant)]
    private static partial Regex Bank();

    /// <summary>So nennen Sparkassen und Volksbanken den Geldautomaten: „GA NR00001234 BLZ…“.</summary>
    [GeneratedRegex(@"^GA\s*NR\s*\d", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CashMachine();

    /// <summary>Bekannte Namen, nach dem ersten Wort abgelegt: So wird je Wort des Textes nur verglichen, was dort beginnen kann.</summary>
    internal sealed class NameTable
    {
        private readonly Dictionary<string, (string Name, C Category, int Rank)[]>.AlternateLookup<ReadOnlySpan<char>> byFirst;

        /// <summary>Namen aus einem Wort.</summary>
        public IEnumerable<(string Word, C Category)> Single => byFirst.Dictionary.Values.SelectMany(v => v).Where(n => !n.Name.Contains(' ')).Select(n => (n.Name, n.Category));

        public IEnumerable<string> Words => byFirst.Dictionary.Values.SelectMany(v => v).SelectMany(n => n.Name.Split(' '));

        public NameTable((C Category, string[] Names)[] rows) =>
            byFirst = rows.SelectMany(r => r.Names.Select(n => (Name: n, r.Category))).Select((n, rank) => (n.Name, n.Category, Rank: rank)).GroupBy(n => n.Name.Split(' ')[0])
                .ToDictionary(g => g.Key, g => g.ToArray(), StringComparer.Ordinal).GetAlternateLookup<ReadOnlySpan<char>>();

        /// <summary>Der längste Treffer sagt am meisten („UBER EATS“ vor „UBER“), bei gleicher Länge der frühere in der Liste.</summary>
        public C? Find(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            var plain = Merchants.Plain(text);
            ReadOnlySpan<char> rest = plain;
            (string Name, C Category, int Rank)? best = null;
            while (rest.Length > 0)
            {
                var end = rest.IndexOf(' ');
                if (byFirst.TryGetValue(end < 0 ? rest : rest[..end], out var known))
                    foreach (var n in known)
                        // Einzelne Buchstaben zählen nur am Anfang: Die Rechtsform „S.C.A.“ ist nicht C&A, die Hausnummer „1 1“ nicht 1&1.
                        if ((rest.Length == plain.Length || n.Name[1] != ' ') && rest.StartsWith(n.Name, StringComparison.Ordinal) && (rest.Length == n.Name.Length || rest[n.Name.Length] == ' ')
                            && (best is not { } b || n.Name.Length > b.Name.Length || (n.Name.Length == b.Name.Length && n.Rank < b.Rank))) best = n;
                if (end < 0) break;
                rest = rest[(end + 1)..];
            }

            return best?.Category;
        }
    }
}
