using System.Numerics;

namespace KryptoSteuer.Application.TaxReturns;

/// <summary>Prüft Steuer-ID und IBAN auf Tippfehler (Länge und Prüfziffer).</summary>
public static class TaxIdentifiers
{
    public static string? Compact(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : new string(value.Where(c => !char.IsWhiteSpace(c)).ToArray()).ToUpperInvariant();

    /// <summary>Steuerliche Identifikationsnummer: 11 Ziffern, erste nicht 0, Prüfziffer nach ISO 7064 Mod 11,10.</summary>
    public static bool IsTaxId(string value)
    {
        var v = Compact(value);
        if (v is not { Length: 11 } || v[0] == '0' || !v.All(char.IsAsciiDigit)) return false;
        var product = 10;
        foreach (var c in v[..10])
        {
            var sum = (c - '0' + product) % 10;
            if (sum == 0) sum = 10;
            product = sum * 2 % 11;
        }

        var check = 11 - product;
        return (check == 10 ? 0 : check) == v[10] - '0';
    }

    /// <summary>IBAN nach ISO 13616 (Modulo 97); deutsche IBAN haben 22 Stellen.</summary>
    public static bool IsIban(string value)
    {
        var v = Compact(value);
        if (v is null || v.Length is < 15 or > 34 || !v.All(char.IsAsciiLetterOrDigit) || !v[..2].All(char.IsAsciiLetter) || !v[2..4].All(char.IsAsciiDigit)) return false;
        if (v.StartsWith("DE", StringComparison.Ordinal) && v.Length != 22) return false;
        var digits = string.Concat((v[4..] + v[..4]).Select(c => char.IsAsciiDigit(c) ? c.ToString() : (c - 'A' + 10).ToString(System.Globalization.CultureInfo.InvariantCulture)));
        return BigInteger.Parse(digits, System.Globalization.CultureInfo.InvariantCulture) % 97 == 1;
    }

    /// <summary>Gekürzt für Karten: nur die letzten drei Stellen.</summary>
    public static string? Mask(string? value) => Compact(value) is { Length: > 3 } v ? "•••• " + v[^3..] : null;
}
