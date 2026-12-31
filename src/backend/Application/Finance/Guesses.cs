using System.Text.RegularExpressions;
using C = KryptoSteuer.Application.Finance.PaymentCategory;

namespace KryptoSteuer.Application.Finance;

/// <summary>
/// Was kein Name sicher verrät, schätzt die App aus Zweck, Zahlungsart, Betrag und Häufigkeit ein und kennzeichnet es als vermutet (<see cref="CategoryBasis.Likely"/>).
/// Gefragt wird nur, was für diesen Haushalt viel Geld ist und sich gar nicht herauslesen lässt. Feste Regeln, keine KI.
/// </summary>
internal static partial class Guesses
{
    /// <summary>Darunter lohnt keine Frage: einzelne Zahlungen an Menschen, einzelne an Läden und alles in einem Jahr. Beim Bezugswert von <see cref="Yardstick"/> sind das 6, 12 und 12 % eines Monatseinkommens.</summary>
    private const decimal LeastPerson = 150m, LeastShop = 300m, LeastYear = 300m;
    /// <summary>So oft im Jahr und im Schnitt so wenig: Dort holt jemand Essen, keine Möbel.</summary>
    private const int LeastVisits = 6;
    private const decimal MostVisit = 30m;

    public static IReadOnlyList<(Payment Payment, C Category, CategoryBasis Basis)> Fill(IReadOnlyList<(Payment Payment, C Category, CategoryBasis Basis)> known, People people, Yardstick yardstick, DateOnly today)
    {
        var since = today.AddYears(-1);
        var open = known.Where(k => k is { Category: C.Unknown, Payment.Amount: < 0 }).Select(k => k.Payment).ToList();
        if (open.Count == 0) return known;
        // Was der Zweck verrät, zählt nicht mehr zu dem, wonach zu fragen wäre.
        var guessed = open.Select(p => (Payment: p, Category: OfPurpose(p))).Where(g => g.Category is not null).ToDictionary(g => g.Payment.Id, g => g.Category!.Value);
        foreach (var shop in open.Where(p => !guessed.ContainsKey(p.Id)).GroupBy(p => KeyOf(p, people)))
        {
            var recent = shop.Where(p => p.Day > since).ToList();
            var category = OfShop([.. shop], recent, people, yardstick);
            var much = -recent.Sum(p => p.Amount) >= yardstick.Of(LeastYear);
            foreach (var p in shop)
                if (!IsWorthAsking(p, much, p.Day > since, people, yardstick)) guessed[p.Id] = category;
        }

        // Was zurückkam, mindert die Ausgabe, zu der es gehört.
        var paid = open.Where(p => Merchants.ShopOf(p) is not null).GroupBy(p => Merchants.ShopOf(p)!.Key).ToDictionary(g => g.Key, g => guessed.GetValueOrDefault(g.MaxBy(p => p.Day)!.Id, C.Unknown));
        foreach (var k in known.Where(k => k is { Category: C.Unknown, Payment.Amount: > 0 }))
            if (Merchants.ShopOf(k.Payment) is not { } shop || !paid.TryGetValue(shop.Key, out var category) || category != C.Unknown) guessed[k.Payment.Id] = Merchants.ShopOf(k.Payment) is { } at && paid.TryGetValue(at.Key, out var same) ? same : C.Other;

        return [.. known.Select(k => k.Category == C.Unknown && guessed.TryGetValue(k.Payment.Id, out var c) ? (k.Payment, c, CategoryBasis.Likely) : k)];
    }

    /// <summary>Alles, worauf eine einzige Antwort passt.</summary>
    private static string KeyOf(Payment p, People people) => Merchants.ShopOf(p) switch
    {
        { Service: true } or null => p.Id,
        { } shop => people.Has(p) ? people.InSeries(p) ? People.SeriesKey(shop.Key, p.Amount) : p.Id : shop.Key,
    };

    private static bool IsWorthAsking(Payment p, bool much, bool recent, People people, Yardstick yardstick)
    {
        // Was vor über einem Jahr war, weiß niemand mehr, und die heutigen Zahlen hängen nicht daran.
        if (!recent || Merchants.ShopOf(p) is { Service: true }) return false;
        if (Merchants.ShopOf(p) is null || people.Has(p)) return -p.Amount >= yardstick.Of(LeastPerson) || (much && people.InSeries(p));
        // An der Kasse kauft man ein; eine Frage ist nur ein großer Einkauf wert.
        return IsPurchase(p) ? -p.Amount >= yardstick.Of(LeastShop) : much;
    }

    private static bool IsPurchase(Payment p) => p.Card || Merchants.IsCard(p.Merchant, p.Purpose) || (p.Purpose is { } purpose && Merchants.IsCardWord(purpose));

    private static C OfShop(IReadOnlyList<Payment> all, IReadOnlyList<Payment> recent, People people, Yardstick yardstick)
    {
        var p = all[0];
        if (Merchants.ShopOf(p) is { Service: true }) return C.Shopping;
        if (IsPurchase(p))
        {
            if (recent.Count < LeastVisits || -recent.Average(r => r.Amount) > yardstick.AtMost(MostVisit)) return C.Shopping;
            var hours = recent.Select(HourOf).OfType<int>().ToList();
            return hours.Count > 0 && hours.Count(h => h is >= 11 and <= 13 or >= 18 and <= 23) * 3 >= hours.Count * 2 ? C.EatingOut : C.Groceries;
        }

        return Merchants.IsAssociation(p) ? C.Leisure : C.Other;
    }

    /// <summary>Ohne Uhrzeit schicken Banken Mitternacht.</summary>
    private static int? HourOf(Payment p) => p.Purpose is { } purpose && Time().Match(purpose) is { Success: true } m && int.Parse(m.Groups[1].ValueSpan) is var hour and > 0 ? hour : null;

    private static C? OfPurpose(Payment p)
    {
        if (p.Purpose is not { } purpose || Merchants.IsCard(p.Merchant, purpose)) return null;
        // „Google Pay“ sagt, womit bezahlt wurde, nicht wofür.
        return Everyday.Find(Pay().Replace(purpose, " "));
    }

    /// <summary>Wofür Menschen einander Geld schicken. Gilt nur, wo der Name nichts verrät.</summary>
    private static readonly Categorizer.NameTable Everyday = new(
    [
        (C.EatingOut, ["ESSEN", "ESSEN GEHEN", "PIZZA", "DOENER", "SUSHI", "BURGER", "FRUEHSTUECK", "BRUNCH", "MITTAG", "MITTAGESSEN", "ABENDESSEN", "KAFFEE", "RESTAURANT", "KNEIPE", "BIER", "GETRAENKE", "COCKTAIL", "COCKTAILS", "LUNCH", "DINNER", "DRINKS", "FOOD"]),
        (C.Groceries, ["LEBENSMITTEL", "WOCHENEINKAUF", "EINKAEUFE", "SUPERMARKT", "GRILLEN", "GROCERIES"]),
        (C.Travel, ["URLAUB", "URLAUBSKASSE", "REISE", "REISEKASSE", "FLUG", "FLUEGE", "FLUGTICKET", "FLUGTICKETS", "HOTEL", "HOSTEL", "UNTERKUNFT", "FERIENWOHNUNG", "FERIENHAUS", "FEWO", "AIRBNB", "SKIURLAUB", "STAEDTETRIP", "KURZTRIP", "TRIP", "CAMPING", "HOLIDAY", "VACATION"]),
        (C.Transport, ["BENZIN", "BENZINGELD", "SPRIT", "SPRITGELD", "TANKEN", "TANKFUELLUNG", "DIESEL", "MAUT", "VIGNETTE", "PARKEN", "PARKTICKET", "TAXI", "BAHNTICKET", "ZUGTICKET", "BAHNFAHRT", "FAHRKARTE", "FAHRTKOSTEN", "MITFAHRT", "MITFAHRGELEGENHEIT", "WINTERREIFEN", "SOMMERREIFEN", "REIFENWECHSEL", "FUEL"]),
        (C.Leisure, ["KINO", "KONZERT", "KONZERTKARTEN", "KONZERTTICKET", "TICKET", "TICKETS", "KARTEN", "FESTIVAL", "STADION", "DAUERKARTE", "EINTRITT", "FUSSBALL", "SKIPASS", "THERME", "BOWLING", "VEREINSBEITRAG", "TRAINING", "MANNSCHAFTSKASSE", "TIPPSPIEL", "PARTY"]),
        (C.Digital, ["NETFLIX", "SPOTIFY", "YOUTUBE", "YOUTUBE PREMIUM", "YT", "YT PREMIUM", "DISNEY", "DISNEY PLUS", "DAZN", "SKY", "ICLOUD", "AMAZON PRIME", "HANDYVERTRAG", "HANDYRECHNUNG", "HANDYTARIF", "WLAN", "STREAMING", "PLAYSTATION PLUS"]),
        (C.Shopping, ["AIRPODS", "IPHONE", "IPAD", "MACBOOK", "HANDY", "SMARTPHONE", "LAPTOP", "TABLET", "KOPFHOERER", "KONSOLE", "SCHUHE", "JACKE", "KLEIDUNG", "KLAMOTTEN", "FAHRRAD", "KLEINANZEIGEN", "EBAY", "VINTED"]),
        (C.Housing, ["MOEBEL", "SOFA", "UMZUG", "RENOVIERUNG", "HANDWERKER", "HEIZUNG", "HEIZOEL", "WASCHMASCHINE", "WG KASSE", "HAUSHALTSKASSE", "PUTZEN", "RENT"]),
        (C.Health, ["ARZT", "ARZTRECHNUNG", "ZAHNARZT", "MEDIKAMENTE", "PHYSIO", "BRILLE", "FRISEUR", "HAARE", "MASSAGE"]),
        (C.Gifts, ["GEBURTSTAG", "HOCHZEIT", "HOCHZEITSGESCHENK", "WEIHNACHTEN", "WEIHNACHTSGESCHENK", "SAMMELGESCHENK", "GUTSCHEIN", "TASCHENGELD", "UNTERHALT", "TAUFE", "KONFIRMATION", "KOMMUNION", "GIFT", "BIRTHDAY"]),
        (C.Education, ["NACHHILFE", "KLASSENFAHRT", "KLASSENKASSE", "SCHULE", "STUDIUM", "KINDERBETREUUNG", "BABYSITTER"]),
        (C.Pets, ["HUND", "KATZE", "HUNDEFUTTER", "KATZENFUTTER", "TIERARZT", "HUNDESITTER"]),
    ]);

    [GeneratedRegex(@"\b(GOOGLE|APPLE|SAMSUNG|GARMIN|AMAZON)[ _-]*PAY(MENTS?)?\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Pay();

    [GeneratedRegex(@"^\d{4}-\d\d-\d\dT(\d\d):\d\d", RegexOptions.CultureInvariant)]
    private static partial Regex Time();
}
