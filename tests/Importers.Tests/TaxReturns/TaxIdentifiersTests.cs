using KryptoSteuer.Application.TaxReturns;

namespace KryptoSteuer.Importers.Tests.TaxReturns;

public sealed class TaxIdentifiersTests
{
    [Theory]
    [InlineData("86095742719", true)]    // amtliches Testbeispiel
    [InlineData("86 095 742 719", true)]
    [InlineData("86095742718", false)]   // Prüfziffer
    [InlineData("06095742719", false)]   // führende Null
    [InlineData("8609574271", false)]
    [InlineData("8609574271A", false)]
    public void Steuer_ID_mit_Pruefziffer(string value, bool valid) => TaxIdentifiers.IsTaxId(value).Should().Be(valid);

    [Theory]
    [InlineData("DE89 3704 0044 0532 0130 00", true)]
    [InlineData("DE89370400440532013001", false)]
    [InlineData("DE8937040044053201300", false)]
    [InlineData("xx", false)]
    public void Iban_mit_Pruefziffer(string value, bool valid) => TaxIdentifiers.IsIban(value).Should().Be(valid);

    [Fact]
    public void Karte_zeigt_nur_die_letzten_Ziffern() => TaxIdentifiers.Mask("86095742719").Should().Be("•••• 719");
}
