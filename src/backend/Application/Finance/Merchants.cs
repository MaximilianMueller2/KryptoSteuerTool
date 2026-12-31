using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace KryptoSteuer.Application.Finance;

/// <param name="Key">Gleich für alle Filialen und Schreibweisen.</param>
public sealed record Shop(string Key, string Name)
{
    /// <summary>Nur der Zahlungsdienst ist bekannt, nicht der Laden dahinter. Jede Zahlung kann etwas anderes sein.</summary>
    public bool Service { get; init; }
}

/// <summary>Macht aus der Schreibweise auf der Abrechnung den Händler dahinter: „REWE Markt 1234“ und „REWE MARKT 0815“ sind derselbe.</summary>
public static partial class Merchants
{
    /// <summary>Händler hinter einem Zahlungsdienst, sonst der Name, wie er ist; <c>null</c>, wenn ihn die Quelle nicht nennt.</summary>
    public static string? NameOf(Payment p) => p.Names.Name;

    internal static PaymentNames NamesOf(string? merchant, string? purpose)
    {
        var name = NameOf(merchant, purpose);
        return new(merchant, purpose, name, name is null ? null : KeyOf(name), name is null ? null : ShopOf(name), name is null ? null : Umlauts.Restore(name));
    }

    private static string? NameOf(string? merchant, string? text)
    {
        var name = merchant?.Trim();
        if (string.IsNullOrEmpty(name)) return null;
        // PayPal nennt den Händler auf dem Kontoauszug nur im Verwendungszweck.
        if (name.StartsWith("PayPal", StringComparison.OrdinalIgnoreCase) && text is { } purpose && PayPalShop().Match(purpose) is { Success: true } shop) name = (shop.Groups[1].Success ? shop.Groups[1] : shop.Groups[2]).Value.Trim();
        var plain = Service().Replace(name, "").Trim();
        return plain.Length >= 3 ? plain : name;
    }

    /// <summary>Kennung eines Vertragspartners: ohne Zahlungsdienst, Filialnummer, Rechtsform und Schreibweise. Aus ihr entstehen Kennungen, die der Nutzer gespeichert hat; nie ändern.</summary>
    public static string? KeyOf(Payment p) => p.Names.Key;

    /// <summary>
    /// Laden hinter der Zahlung, über alle Filialen: Banken hängen Straße und Ort an („Kaufland Beispielstadt//Beispielstadt/DE“), Ketten ihre Filialnummer. Für eigene Regeln und zum Zusammenfassen.
    /// </summary>
    public static Shop? ShopOf(Payment p) => p.Names.Shop;

    private static Shop? ShopOf(string name)
    {
        name = Thanks().Replace(WithoutAddress(name), "").Trim();
        var readable = Umlauts.Restore(name);
        if (ChainOf(Plain(readable)) is { } chain) return new(Plain(chain), chain);
        // Die Kennung folgt der Schreibweise der Bank, sonst gälten gespeicherte Regeln nicht mehr.
        return KeyOf(name) is { } key ? new(key, readable) { Service = PayServices.Contains(key.Split(' ')[0]) } : null;
    }

    /// <summary>Name zum Erkennen: wie die Bank ihn schreibt, mit ergänzten Umlauten.</summary>
    public static string? ReadableOf(Payment p) => p.Names.Readable;

    /// <summary>Dienste, die für viele Läden abbuchen.</summary>
    private static readonly HashSet<string> PayServices = new(StringComparer.Ordinal) { "PAYPAL", "KLARNA", "RIVERTY", "AFTERPAY", "RATEPAY", "UNZER", "MOLLIE", "ADYEN", "STRIPE", "SUMUP", "ZETTLE", "PAYONE", "NEXI", "WORLDLINE", "COMPUTOP", "HEIDELPAY", "BILLPAY", "SECUPAY" };

    /// <summary>Hier steht sicher ein Unternehmen, kein Mensch: Karte oder Rechtsform.</summary>
    public static bool IsBusiness(Payment p) => p.Card || IsCard(p.Merchant, p.Purpose) || (p.Purpose is { } purpose && CardWords().IsMatch(purpose)) || (NameOf(p) is { } name && Plain(name).Split(' ').Any(Companies.Contains));

    private static readonly HashSet<string> Companies = new(StringComparer.Ordinal) { "GMBH", "MBH", "AG", "KG", "KGAA", "SE", "UG", "OHG", "LTD", "INC", "SARL", "BV" };

    /// <summary>Zahlung mit der Girokarte, erkennbar am Zeitstempel der Karte oder an der Anschrift des Ladens.</summary>
    public static bool IsCard(string? name, string? purpose) => (purpose is not null && Debit().IsMatch(purpose)) || (name is not null && Address().IsMatch(name));

    /// <summary>Eingetragener Verein. In <see cref="NameOf(Payment)"/> steht der Zusatz nicht mehr.</summary>
    internal static bool IsAssociation(Payment p) => p.Merchant is { } name && Association().IsMatch(name);

    [GeneratedRegex(@"\be\.? ?v\.?(?=\s|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Association();

    internal static bool IsCardWord(string purpose) => CardWords().IsMatch(purpose);

    private static string WithoutAddress(string name)
    {
        if (Address().Match(name) is not { Success: true } m) return name;
        var (shop, town) = (m.Groups[1].Value.Trim(), Plain(m.Groups[2].Value));
        if (shop.Length < 3) return name;
        if (Plain(shop) == town) return shop;
        // „Kaufland Beispielstadt“ in Beispielstadt: Der Ort gehört nicht zum Namen.
        var cut = shop.LastIndexOf(' ');
        while (cut > 0 && Plain(shop[cut..]) is var end && end.Length > 0 && (town == end || town.EndsWith(" " + end, StringComparison.Ordinal)))
        {
            (shop, town) = (shop[..cut].TrimEnd(), town[..^end.Length].TrimEnd());
            cut = town.Length == 0 ? -1 : shop.LastIndexOf(' ');
        }

        return shop;
    }

    /// <summary>Ketten, deren Filialen zusammengehören. Erkannt am Anfang des Namens.</summary>
    private static readonly (string Name, string[] Starts)[] Chains =
    [
        .. new[]
        {
            "REWE", "EDEKA", "Lidl", "ALDI", "Kaufland", "PENNY", "Netto", "NORMA", "tegut", "Globus", "Alnatura", "Rossmann", "IKEA", "OBI", "BAUHAUS", "HORNBACH", "toom", "MediaMarkt", "Saturn", "DECATHLON", "Primark", "TK Maxx",
            "Action", "TEDi", "KiK", "Woolworth", "Shell", "Aral", "Esso", "Starbucks", "Subway", "Burger King", "KFC", "Thalia", "Fressnapf", "Zalando", "Deichmann",
        }.Select(n => (n, new[] { Plain(n) })),
        ("EDEKA", ["E CENTER"]), ("McDonald’s", ["MCDONALDS", "MCDONALD S", "MC DONALDS"]), ("dm", ["DM DROGERIE", "DM DROGERIEMARKT", "DM FIL", "DM DROGERIE MARKT"]), ("Amazon", ["AMAZON", "AMZN"]), ("MediaMarkt", ["MEDIA MARKT"]),
        ("H&M", ["H M"]), ("C&A", ["C A"]), ("Müller Drogerie", ["MUELLER DROGERIE"]),
    ];

    /// <summary>Dieselbe Marke, aber ein anderes Geschäft: „ALDI TALK“ ist kein Supermarkt.</summary>
    private static readonly HashSet<string> OtherBusiness = new(StringComparer.Ordinal)
    {
        "TALK", "CONNECT", "MOBIL", "MOBILE", "SMART", "REISEN", "STROM", "ENERGIE", "ENERGY", "BANK", "VERSICHERUNG", "PRIME", "MUSIC", "DIGITAL", "WEB", "AWS", "KINDLE", "RECHARGE",
    };

    private static string? ChainOf(string plain)
    {
        foreach (var (name, starts) in Chains)
            foreach (var start in starts)
                if (plain == start || (plain.StartsWith(start, StringComparison.Ordinal) && plain[start.Length] == ' '))
                    return plain.Length > start.Length && plain[(start.Length + 1)..].Split(' ').Any(OtherBusiness.Contains) ? null : name;
        return null;
    }

    internal static string? KeyOf(string name)
    {
        var words = Plain(name).Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        var kept = words.Where(w => !w.Any(char.IsDigit) && !LegalForms.Contains(w)).ToList();
        // „1 1“ (1&1) bestünde sonst aus nichts.
        return string.Join(' ', kept.Count > 0 ? kept : words) is { Length: > 0 } key ? key : null;
    }

    private static readonly HashSet<string> LegalForms = new(StringComparer.Ordinal) { "GMBH", "MBH", "AG", "KG", "CO", "SE", "UG", "OHG", "EK", "EV", "LTD", "INC", "SARL", "BV" };

    /// <summary>Großbuchstaben ohne Umlaute und Satzzeichen.</summary>
    public static string Plain(string text)
    {
        // Läuft je Zahlung mehrmals. Fast alle Namen bestehen nur aus diesen Zeichen, alles andere geht den ausführlichen Weg.
        var plain = new StringBuilder(text.Length + 4);
        foreach (var c in text)
            if (c is (>= 'A' and <= 'Z') or (>= '0' and <= '9')) plain.Append(c);
            else if (c is >= 'a' and <= 'z') plain.Append((char)(c - 'a' + 'A'));
            else if (c < 128)
            {
                if (plain.Length > 0 && plain[^1] != ' ') plain.Append(' ');
            }
            else if (c is 'ä' or 'Ä') plain.Append("AE");
            else if (c is 'ö' or 'Ö') plain.Append("OE");
            else if (c is 'ü' or 'Ü') plain.Append("UE");
            else if (c is 'ß') plain.Append("SS");
            else return PlainOfAny(text);
        if (plain.Length > 0 && plain[^1] == ' ') plain.Length--;
        return plain.ToString();
    }

    private static string PlainOfAny(string text)
    {
        var result = new StringBuilder(text.Length);
        foreach (var c in text.Replace("ß", "ss").Replace("Ä", "Ae").Replace("Ö", "Oe").Replace("Ü", "Ue").Replace("ä", "ae").Replace("ö", "oe").Replace("ü", "ue").ToUpperInvariant().Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) result.Append(char.IsLetterOrDigit(c) ? c : ' ');
        return Spaces().Replace(result.ToString(), " ").Trim();
    }

    [GeneratedRegex(@"^(?:PAYPAL|PP|SUMUP|SUM UP|SQ|ZETTLE|IZ|STRIPE|KLARNA|GOOGLE PAY|LS|NYX)\s*[*_]+\s*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Service();

    [GeneratedRegex(@"(?:Ihr Einkauf bei|Einkauf bei)\s+([^,;]{2,60})|PP\.\d+\.PP[\s/.]*(\w[^,;]{1,60}),\s*Ihr Eink", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PayPalShop();

    /// <summary>Anhang der Kartenzahlungen auf dem Kontoauszug: „/Straße/Ort/DE“.</summary>
    [GeneratedRegex(@"^([^/]+)/(?:.*/)?([^/]*)/\s*[A-Z]{2,3}\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex Address();

    [GeneratedRegex(@"^\d{4}-\d\d-\d\dT\d\d:\d\d.*\bDebitk", RegexOptions.CultureInvariant)]
    private static partial Regex Debit();

    /// <summary>So nennen Banken Kartenumsätze, an der Kasse wie im Netz.</summary>
    [GeneratedRegex(@"\b(?:KARTENZAHLUNG|KARTENUMSATZ|DEBITKARTENUMSATZ|KARTENKAUF|VISA|MASTERCARD|MAESTRO|GIROCARD|CARD PURCHASE|CARD PAYMENT|POS PURCHASE|DEBIT CARD|PAIEMENT PAR CARTE|PAGO CON TARJETA)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CardWords();

    [GeneratedRegex(@"\s+(?:sagt\s+danke|dankt)\b.*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Thanks();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
