using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Importers.Tests.Market;

public class MarketSignalTests
{
    private static readonly DateOnly Start = new(2015, 1, 1);
    private static readonly DateOnly Today = Start.AddDays(1999);

    private static IReadOnlyList<MarketSignal> Build(params (string Id, SeriesPoint[] Points)[] series) =>
        MarketSignals.Build(new(Start, Enumerable.Repeat(100d, 2000).ToArray(), series.ToDictionary(s => s.Id, s => (IReadOnlyList<SeriesPoint>)s.Points), [], null));

    [Fact]
    public void Ohne_Daten_gibt_es_keine_Aussage_statt_einer_geratenen() =>
        Build().Select(s => s.Id).Should().Equal(["trend"], "nur der Kurs selbst ist bekannt");

    [Fact]
    public void Fondsbestand_folgt_den_Anteilen_und_Kaeufe_gelten_als_guenstig()
    {
        // 1.000 Anteile stehen für 10 BTC; vor 40 Tagen waren es 900 Anteile.
        SeriesPoint[] shares = [new(Today.AddDays(-40), 900), new(Today.AddDays(-2), 1000)];
        SeriesPoint[] bitcoin = [new(Today.AddDays(-2), 10)];

        MarketSignals.Holdings(shares, bitcoin)[^1].Value.Should().Be(10);
        ((double)MarketSignals.Holdings(shares, bitcoin)[0].Value).Should().BeApproximately(9, 0.01);
        var signal = Build((MarketIds.IbitShares, shares), (MarketIds.IbitBitcoin, bitcoin)).Single(s => s.Id == "etf");
        signal.Reading.Should().Be("Der Bitcoin-Fonds von BlackRock (IBIT) hat in 30 Tagen 1 BTC zugekauft.");
        signal.Tone.Should().Be(1);
        MarketSignals.Holdings(shares, []).Should().BeEmpty("ohne bekannten Bestand wird keiner geraten");
    }

    [Fact]
    public void Sprung_im_Boersenbestand_gilt_als_Datenproblem_und_nicht_als_gutes_Zeichen()
    {
        SeriesPoint[] Supply(decimal last) => [.. Enumerable.Range(0, 120).Select(i => new SeriesPoint(Today.AddDays(i - 119), i == 119 ? last : 2_000_000 - i * 1000))];

        var steady = Build((MarketIds.ExchangeSupply, Supply(1_880_000))).Single(s => s.Id == "exchange");
        steady.Tone.Should().Be(1);
        steady.Reading.Should().Contain("gesunken");

        var jump = Build((MarketIds.ExchangeSupply, Supply(1_700_000))).Single(s => s.Id == "exchange");
        jump.Tone.Should().BeNull();
        jump.Evidence.Should().BeNull();
        jump.Reading.Should().StartWith("Gerade nicht aussagekräftig");
    }

    [Theory]
    [InlineData(20, 1, "extreme Angst")]
    [InlineData(50, 0, "neutral")]
    [InlineData(80, -1, "extreme Gier")]
    public void Angst_gilt_als_guenstig_und_Gier_als_unguenstig(int value, int tone, string word)
    {
        var signal = Build((MarketSeries.FearGreed, [new(Today, value)])).Single(s => s.Id == "fear");

        signal.Tone.Should().Be(tone);
        signal.Reading.Should().Contain(word);
    }

    [Theory]
    [InlineData(99.0, 98.0, CyclePhase.Contraction)]
    [InlineData(98.0, 99.0, CyclePhase.Recovery)]
    [InlineData(100.5, 101.0, CyclePhase.Expansion)]
    [InlineData(101.0, 100.5, CyclePhase.Slowdown)]
    public void Konjunkturphase_ergibt_sich_aus_Lage_und_Richtung(double before, double now, CyclePhase phase) =>
        MarketSignals.Phase([new(Start, (decimal)before), new(Start.AddMonths(1), 100), new(Start.AddMonths(2), 100), new(Start.AddMonths(3), (decimal)now)]).Should().Be(phase);

    [Fact]
    public void Sahm_Regel_misst_den_Anstieg_ueber_das_Tief_der_zwoelf_Monate_davor()
    {
        // 14 Monate 4,0 %, danach drei Monate 4,6 %: Dreimonatsschnitt 4,6, Tief davor 4,0.
        var rates = Enumerable.Range(0, 17).Select(i => new SeriesPoint(Start.AddMonths(i), i < 14 ? 4.0m : 4.6m)).ToArray();

        MarketSignals.Sahm(rates)[^1].Should().Be(new SeriesPoint(Start.AddMonths(16), 0.6m));
        MarketSignals.Sahm(rates[..5]).Should().BeEmpty();
    }

    [Fact]
    public void Zufluesse_sind_neue_Anteile_mal_Wert_je_Anteil() =>
        MarketService.Flows([new(Start, 100), new(Start.AddDays(1), 150), new(Start.AddDays(2), 140)], [new(Start.AddDays(1), 20), new(Start.AddDays(2), 30)])
            .Should().Equal(new SeriesPoint(Start.AddDays(1), 1000), new SeriesPoint(Start.AddDays(2), -300));

    [Fact]
    public void Netto_Liquiditaet_rechnet_die_Einheiten_der_Quelle_um()
    {
        // Bilanz und Regierungskonto stehen in Millionen, das geparkte Geld in Milliarden USD.
        var series = new Dictionary<string, IReadOnlyList<SeriesPoint>>
        {
            [MarketIds.FedAssets] = [new(Start, 7_000_000)], [MarketIds.FedTreasury] = [new(Start, 800_000)], [MarketIds.FedReverseRepo] = [new(Start, 200)],
        };

        MarketService.NetLiquidity(series).Should().Equal(new SeriesPoint(Start, 6000));
    }

    [Fact]
    public void Verstrichenes_Zyklustief_wird_benannt_statt_uebergangen()
    {
        var theory = new CycleTheory(new(500, 550), new(360, 380), new(2028, 4, 20), new(Today.AddDays(-50), Today.AddDays(-30)), new(new(2029, 9, 1), new(2029, 10, 1)));
        CycleExtreme[] extremes = [new(Today.AddDays(-410), 200, true, true), new(Today.AddDays(-5), 80, false, false)];

        var signal = MarketSignals.Build(new(Start, Enumerable.Repeat(100d, 2000).ToArray(), new Dictionary<string, IReadOnlyList<SeriesPoint>>(), extremes, theory)).Single(s => s.Id == "cycle");

        signal.Tone.Should().Be(0);
        signal.Reading.Should().Contain("noch nicht bestätigt");
    }
}
