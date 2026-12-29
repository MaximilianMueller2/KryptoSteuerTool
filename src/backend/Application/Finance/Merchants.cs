using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace KryptoSteuer.Application.Finance;

/// <summary>Macht aus der Schreibweise auf der Abrechnung den Händler dahinter: „REWE Markt 1234“ und „REWE MARKT 0815“ sind derselbe.</summary>
public static partial class Merchants
{
    /// <summary>Händler hinter einem Zahlungsdienst, sonst der Name, wie er ist; <c>null</c>, wenn ihn die Quelle nicht nennt.</summary>
    public static string? NameOf(Payment p)
    {
        var name = p.Merchant?.Trim();
        if (string.IsNullOrEmpty(name)) return null;
        // PayPal nennt den Händler auf dem Kontoauszug nur im Verwendungszweck.
        if (name.StartsWith("PayPal", StringComparison.OrdinalIgnoreCase) && p.Purpose is { } purpose && PayPalShop().Match(purpose) is { Success: true } shop) name = shop.Groups[1].Value.Trim();
        var plain = Service().Replace(name, "").Trim();
        return plain.Length >= 3 ? plain : name;
    }

    /// <summary>Kennung für eigene Regeln: ohne Zahlungsdienst, Filialnummer, Rechtsform und Schreibweise.</summary>
    public static string? KeyOf(Payment p)
    {
        if (NameOf(p) is not { } name) return null;
        var words = Plain(name).Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        var kept = words.Where(w => !w.Any(char.IsDigit) && !LegalForms.Contains(w)).ToList();
        // „1 1“ (1&1) bestünde sonst aus nichts.
        return string.Join(' ', kept.Count > 0 ? kept : words) is { Length: > 0 } key ? key : null;
    }

    private static readonly HashSet<string> LegalForms = new(StringComparer.Ordinal) { "GMBH", "MBH", "AG", "KG", "CO", "SE", "UG", "OHG", "EK", "EV", "LTD", "INC", "SARL", "BV" };

    /// <summary>Großbuchstaben ohne Umlaute und Satzzeichen.</summary>
    public static string Plain(string text)
    {
        var result = new StringBuilder(text.Length);
        foreach (var c in text.Replace("ß", "ss").Replace("Ä", "Ae").Replace("Ö", "Oe").Replace("Ü", "Ue").Replace("ä", "ae").Replace("ö", "oe").Replace("ü", "ue").ToUpperInvariant().Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) result.Append(char.IsLetterOrDigit(c) ? c : ' ');
        return Spaces().Replace(result.ToString(), " ").Trim();
    }

    [GeneratedRegex(@"^(?:PAYPAL|PP|SUMUP|SUM UP|SQ|ZETTLE|IZ|STRIPE|KLARNA|GOOGLE PAY|LS|NYX)\s*[*_]+\s*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Service();

    [GeneratedRegex(@"(?:Ihr Einkauf bei|Einkauf bei)\s+([^,;]{2,60})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PayPalShop();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
