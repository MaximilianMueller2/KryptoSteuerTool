using KryptoSteuer.TaxEngine.Pricing;

namespace KryptoSteuer.TaxEngine.Tests;

/// <summary>Kursnachweis: jede Kursabfrage der Engine wird mit Kursdatum und Quelle festgehalten.</summary>
public sealed class RecordingPriceBookTests
{
    [Fact]
    public void Gefundene_Kurse_werden_mit_Kursdatum_festgehalten_fehlende_nicht()
    {
        var usdc = Guid.NewGuid();
        var quoted = new DateTimeOffset(2024, 12, 30, 0, 0, 0, TimeSpan.Zero);
        var book = new RecordingPriceBook(new InMemoryPriceBook().Add(usdc, quoted, 0.96m, "EZB"));

        var at = new DateTimeOffset(2024, 12, 31, 22, 45, 0, TimeSpan.Zero);
        book.Find(usdc, at)!.EurPrice.Should().Be(0.96m);
        book.Find(Guid.NewGuid(), at).Should().BeNull();

        book.Uses.Should().ContainSingle().Which.Should().Be(new PriceUse(usdc, at, 0.96m, "EZB", quoted));
    }
}
