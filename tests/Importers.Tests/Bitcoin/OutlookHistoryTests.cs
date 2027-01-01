using System.Text.Json;
using FluentAssertions;
using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Importers.Tests.Bitcoin;

/// <summary>Die Rückrechnung übersteht einen Neustart. Das ist nur richtig, wenn sie danach dasselbe sagt und nichts Veraltetes gilt.</summary>
public class OutlookHistoryTests
{
    private static readonly DateOnly Start = CycleModelTests.Start;
    private static readonly double[] Bitcoin = CycleModelTests.Closes();

    private static Driver Push(Func<int, double> value) => new("fear-greed", [[.. Enumerable.Range(0, Bitcoin.Length).Select(value)]]);

    /// <summary>Wirkt auf den Kurs ein, damit das Modell ihm ein Gewicht gibt.</summary>
    private static double Wave(int i) => Math.Sin(i / 40d);

    [Fact]
    public void Gespeichert_und_wieder_gelesen_ergibt_sich_dieselbe_Prognose()
    {
        var fresh = PriceOutlook.Calculate(Bitcoin, Start, drivers: [Push(Wave)])!;

        var again = PriceOutlook.Calculate(Bitcoin, Start, drivers: [Push(Wave)], history: OutlookHistory.Read(fresh.History!.Write()))!;

        JsonSerializer.Serialize(again).Should().Be(JsonSerializer.Serialize(fresh));
        again.History!.Write().Should().Be(fresh.History.Write());
        fresh.Models[0].Horizons[0].Checks.Should().BeGreaterThan(10, "sonst wäre nichts geprüft");
    }

    [Fact]
    public void Werte_der_letzten_vier_Wochen_aendern_die_Rueckrechnung_nicht_aeltere_schon()
    {
        string With(int days) => PriceOutlook.Calculate(Bitcoin, Start, drivers: [Push(i => i >= Bitcoin.Length - days ? Wave(i) + 2 : Wave(i))])!.History!.Write();

        With(OutlookHistory.UnusedDays).Should().Be(With(0));
        With(400).Should().NotBe(With(0));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("{\"Walk\":[],\"Hits\":[1,2,3],\"Count\":[1,2],\"Scenarios\":{},\"Mix\":[],\"Cycle\":[]}")]
    public void Unlesbares_gilt_als_nicht_vorhanden(string json) => OutlookHistory.Read(json).Should().BeNull();

    [Fact]
    public void Neu_gerechnet_wird_wenn_sich_etwas_aendert_das_eingeht()
    {
        double[] closes = [1, 2, 3, 4];
        string Of(string symbol = "ETH", int day = 0, double[]? with = null, string shared = "x") => OutlookHistory.InputsOf(symbol, Start.AddDays(day), with ?? closes, shared);

        Of(with: [1, 2, 3, 5]).Should().Be(Of(), "der laufende Tag zählt nicht mit");
        new[] { Of(), Of("SOL"), Of(day: 1), Of(with: [1, 2, 9, 4]), Of(with: [1, 2, 3, 4, 4]), Of(shared: "y") }.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Gemeinsame_Reihen_zaehlen_nur_bis_vor_vier_Wochen()
    {
        double[] bitcoin = [.. Enumerable.Range(1, 100).Select(i => (double)i)];
        string Of(int changed = -1, double[]? coin = null, string group = "all") =>
            OutlookHistory.InputsOf([[.. Enumerable.Range(0, 100).Select(i => new SeriesPoint(Start.AddDays(i), i == changed ? 99 : 1))]], coin ?? bitcoin, Start, group);

        Of(72).Should().Be(Of());
        Of(71).Should().NotBe(Of(), "den kennt die jüngste geprüfte Prognose womöglich schon");
        Of(coin: [.. bitcoin[..^1], 7]).Should().Be(Of());
        Of(coin: [7, .. bitcoin[1..]]).Should().NotBe(Of());
        Of(group: "some").Should().NotBe(Of());
    }

    [Fact]
    public void Ohne_gespeicherte_Kurse_gibt_es_trotzdem_eine_Kennung()
    {
        // So sieht es nach einer frischen Installation aus: kein Kurs, kein erster Tag.
        var empty = OutlookHistory.InputsOf([[]], [], default, "none");
        empty.Should().NotBe(OutlookHistory.InputsOf([[new(new DateOnly(2020, 1, 1), 1m)]], [1], new DateOnly(2020, 1, 1), "none"));
        OutlookHistory.InputsOf("BTC", default, [], empty).Should().NotBeEmpty();
    }
}
