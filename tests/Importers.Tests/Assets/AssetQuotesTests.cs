using System.Text.Json;
using KryptoSteuer.Application.Assets;

namespace KryptoSteuer.Importers.Tests.Assets;

public class AssetQuotesTests
{
    /// <summary>Montag, 21 Uhr in Berlin, 15 Uhr in New York.</summary>
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 20, 0, 0, TimeSpan.Zero);

    private static string Row(string id, string last, string open) => $$"""{"instId":"{{id}}","last":"{{last}}","open24h":"{{open}}","ts":"{{Now.AddSeconds(-5).ToUnixTimeMilliseconds()}}"}""";
    private static string List(params string[] rows) => $$"""{"code":"0","data":[{{string.Join(',', rows)}}]}""";

    [Fact]
    public void Laufende_Kurse_stehen_in_Euro_je_ueblicher_Einheit()
    {
        var quotes = AssetQuotes.Read(List(Row("XAU-USDT-SWAP", "4000", "3200"), Row("XCU-USDT-SWAP", "5", "5"), Row("US500-USDT-SWAP", "7000", "7070"), Row("EWJ-USDT-SWAP", "90", "80"), Row("CL-USDT-SWAP", "60", "60"), Row("BTC-USDT-SWAP", "1", "1")));
        var live = AssetQuotes.Build(quotes, 0.8m, Now).ToDictionary(a => a.Id);

        live.Keys.Should().BeEquivalentTo("gold", "copper", "us", "japan");
        live["gold"].Should().BeEquivalentTo(new { Price = 3200m, Unit = "Feinunze", Change24h = 25d, Regular = true, AtUtc = Now.AddSeconds(-5) });
        live["copper"].Price.Should().BeApproximately(8818.5m, 0.1m, "je Tonne statt je Pfund");
        live["us"].Price.Should().Be(7000, "Indexpunkte sind kein Geldbetrag");
        live["us"].Change24h.Should().Be(-0.99);
        live["japan"].Price.Should().BeNull("der Wert eines Fondsanteils sagt niemandem etwas");
        live["japan"].Change24h.Should().Be(12.5);
    }

    [Fact]
    public void Ohne_Wechselkurs_gibt_es_keinen_Euro_Preis_und_ohne_Vortag_keine_Veraenderung()
    {
        var live = AssetQuotes.Build(AssetQuotes.Read(List(Row("XAU-USDT-SWAP", "4000", ""), Row("US500-USDT-SWAP", "7000", "7000"), Row("XAG-USDT-SWAP", "", "3"))), null, Now).ToDictionary(a => a.Id);
        live.Keys.Should().BeEquivalentTo("gold", "us");
        live["gold"].Should().BeEquivalentTo(new { Price = (decimal?)null, Change24h = (double?)null });
        live["us"].Price.Should().Be(7000);
    }

    [Fact]
    public void Seit_Stunden_unbewegte_Kontrakte_gelten_nicht_als_laufend() =>
        AssetQuotes.Build(AssetQuotes.Read(List(Row("XAU-USDT-SWAP", "4000", "4000"))), 0.8m, Now.AddHours(2)).Should().BeEmpty();

    [Fact]
    public void Anderer_Aufbau_ist_ein_Fehler_und_keine_leere_Liste() =>
        ((Action)(() => AssetQuotes.Read("{\"code\":\"50011\"}"))).Should().Throw<JsonException>();

    [Theory]
    [InlineData("2026-12-28T15:00Z", true, true)] // Montag, 10 Uhr in New York
    [InlineData("2026-12-28T14:00Z", false, true)] // vor der Eröffnung
    [InlineData("2026-07-06T13:45Z", true, true)] // Sommerzeit: 9.45 Uhr
    [InlineData("2026-12-26T15:00Z", false, false)] // Samstag
    [InlineData("2026-12-25T23:00Z", false, false)] // Freitag nach 17 Uhr
    [InlineData("2026-12-27T23:30Z", false, true)] // Sonntag nach 18 Uhr
    public void Handelszeiten_richten_sich_nach_New_York(string at, bool stocks, bool commodities)
    {
        var time = DateTimeOffset.Parse(at, System.Globalization.CultureInfo.InvariantCulture);
        AssetQuotes.IsRegular(AssetClass.Stocks, time).Should().Be(stocks);
        AssetQuotes.IsRegular(AssetClass.Commodities, time).Should().Be(commodities);
    }
}
