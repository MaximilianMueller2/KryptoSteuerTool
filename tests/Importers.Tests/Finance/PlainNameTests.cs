using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using FluentAssertions;
using KryptoSteuer.Application.Finance;

namespace KryptoSteuer.Importers.Tests.Finance;

/// <summary>An der einheitlichen Schreibweise hängen gespeicherte Regeln und Kennungen: Die schnelle Fassung muss immer dasselbe ergeben wie diese ausführliche.</summary>
public sealed class PlainNameTests
{
    private static string Slow(string text)
    {
        var result = new StringBuilder();
        foreach (var c in text.Replace("ß", "ss").Replace("Ä", "Ae").Replace("Ö", "Oe").Replace("Ü", "Ue").Replace("ä", "ae").Replace("ö", "oe").Replace("ü", "ue").ToUpperInvariant().Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) result.Append(char.IsLetterOrDigit(c) ? c : ' ');
        return Regex.Replace(result.ToString(), @"\s+", " ").Trim();
    }

    [Theory]
    [InlineData("  Müller & Söhne GmbH  ", "MUELLER SOEHNE GMBH")]
    [InlineData("Straßenbahn", "STRASSENBAHN")]
    [InlineData("Café Crème", "CAFE CREME")]
    [InlineData("Mu\u0308ller", "MULLER")]
    [InlineData("H&M 0815*A1", "H M 0815 A1")]
    [InlineData("…", "")]
    [InlineData("", "")]
    public void Schreibweise(string text, string plain) => Merchants.Plain(text).Should().Be(plain).And.Be(Slow(text));

    [Fact]
    public void Schnelle_und_ausfuehrliche_Fassung_stimmen_fuer_beliebige_Texte_ueberein()
    {
        const string Letters = "aZ09 äÖüß&.*/-\t’éÅıſ½ﬁ€\u0308Ωя中\u00a0";
        var random = new Random(127);
        for (var i = 0; i < 20_000; i++)
        {
            var text = string.Concat(Enumerable.Range(0, random.Next(12)).Select(_ => Letters[random.Next(Letters.Length)]));
            Merchants.Plain(text).Should().Be(Slow(text), "der Text war „{0}“", text);
        }
    }

    [Theory]
    [InlineData("UBER EATS UBER", PaymentCategory.EatingOut)]
    [InlineData("SUPER REWELA", PaymentCategory.Unknown)]
    [InlineData("Laden im HOTEL", PaymentCategory.Travel)]
    // Gleich lange Namen: Es zählt der, der in der Liste zuerst steht.
    [InlineData("OTTO ALDI", PaymentCategory.Groceries)]
    [InlineData("ALDI OTTO", PaymentCategory.Groceries)]
    public void Der_laengste_bekannte_Name_zaehlt(string merchant, PaymentCategory category) =>
        Categorizer.Of(new Payment("a", Guid.Empty, default, -1m) { Merchant = merchant }, CategoryRules.Empty).Category.Should().Be(category);
}
