using System.Globalization;
using System.Text;

namespace KryptoSteuer.Application.Equities;

/// <summary>Vergleichbarer Name eines Unternehmens: Großbuchstaben ohne Zeichen, Umlaute, Rechtsform und Aktiengattung.</summary>
public static class CompanyKey
{
    private static readonly HashSet<string> Tail =
        ["COM", "KGAA", "CO", "INC", "CORP", "CORPORATION", "COMPANY", "LTD", "LIMITED", "PLC", "AG", "SA", "NV", "SE", "SPA", "AB", "ASA", "ADR", "ADS", "GDR", "REG", "SHS", "CLASS", "A", "B", "C", "N", "V", "VZ", "ST", "PREF", "PRF", "PS", "PAR", "ORD", "HOLDING", "HOLDINGS", "GROUP", "THE"];

    public static string Of(string name)
    {
        // Die US-Börsenaufsicht hängt das Land an: „/DE/“.
        var slash = name.IndexOf('/', StringComparison.Ordinal);
        var text = (slash > 0 ? name[..slash] : name).ToUpperInvariant().Replace("Ä", "AE").Replace("Ö", "OE").Replace("Ü", "UE").Normalize(NormalizationForm.FormD);
        var clean = new StringBuilder(text.Length);
        foreach (var c in text)
            if (char.IsLetterOrDigit(c)) clean.Append(c);
            else if (c is not '\'' && CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) clean.Append(' ');
        var words = clean.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        while (words.Count > 1 && Tail.Contains(words[^1])) words.RemoveAt(words.Count - 1);
        return string.Join(' ', words);
    }
}
