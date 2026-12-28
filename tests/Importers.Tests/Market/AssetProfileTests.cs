using KryptoSteuer.Application.Assets;

namespace KryptoSteuer.Importers.Tests.Market;

public class AssetProfileTests
{
    [Fact]
    public void Jeder_Markt_und_jeder_Rohstoff_hat_genau_einen_Steckbrief() =>
        AssetProfiles.All.Select(p => p.Id).Should().BeEquivalentTo(AssetCatalog.All.Select(a => a.Id));

    [Fact]
    public void Jeder_Steckbrief_ist_vollstaendig_kurz_und_belegt()
    {
        foreach (var p in AssetProfiles.All)
        {
            p.What.Should().NotBeNullOrWhiteSpace(p.Id).And.EndWith(".", p.Id);
            p.Now.Should().NotBeNullOrWhiteSpace(p.Id).And.EndWith(".", p.Id);
            (p.What.Length <= 180 && p.Now.Length <= 280).Should().BeTrue($"{p.Id} soll auf einen Blick lesbar sein");
            p.Helps.Should().NotBeEmpty(p.Id).And.HaveCountLessThanOrEqualTo(3, p.Id);
            p.Hurts.Should().NotBeEmpty(p.Id).And.HaveCountLessThanOrEqualTo(3, p.Id);
            p.Sources.Should().NotBeEmpty(p.Id).And.OnlyContain(s => s.Url.StartsWith("https://") && s.Title.Length > 0, p.Id);
            p.AsOf.Should().BeAfter(new DateOnly(2026, 1, 1));
        }
    }

    [Fact]
    public void Nur_Rohstoffe_sagen_wie_man_sie_halten_kann()
    {
        foreach (var asset in AssetCatalog.All) (AssetProfiles.Of(asset.Id)!.Hold is not null).Should().Be(asset.Class == AssetClass.Commodities, asset.Id);
        AssetProfiles.Of("bitcoin").Should().BeNull();
    }
}
