using System.Text.Json;
using KryptoSteuer.Application.Ai;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Charting;
using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Importers.Tests.Ai;

/// <summary>Was an die KI geht und was von ihrer Antwort übrig bleibt.</summary>
public class AiPromptTests
{
    private static readonly DateOnly Start = new(2026, 1, 1);
    private static readonly AiUsage Used = new(1_000_000, 100_000, 0, 0, 3);

    private static ForecastView Forecast()
    {
        double[] band = [.. Enumerable.Repeat(100_000d, 366)];
        return new(Start, [.. Enumerable.Range(0, 100).Select(i => i == 50 ? 120_000d : 100_000d)], [],
            new(Start.AddDays(99), 100_000, [new(OutlookModel.Walk, new(band, band, band, band, band), [new(30, 0.5, 0.2, 0.15, 0.82, 0.55, 400), new(90, 0.55, 0.36, 0.24, 0.8, 0.5, 400), new(365, 0.6, 0.5, 0.3, 0.8, 0.5, 300)], [])],
                new(new(false, Start.AddDays(50), 80_000, new(0.6, 0.9, 0.3), null), [new(true, new(2029, 3, 1), new(2029, 8, 1), new(2030, 1, 1), 110_000, 140_000, 170_000, 210_000, 290_000)], []), null),
            [new(0.3, WaveSetup.Third, false, [], 40_600, 125_000, 17, 20, 0.6)]);
    }

    private static readonly ChartSummary[] Charts =
    [
        new("4h", 100_000, new(TrendState.Down, 5, 104_000, false), [TurnSign.Stretched, TurnSign.Level], [], new(false, 10, 13, 20, 96_000, 98_000, 4, 25, null), null,
            [new(PatternId.FallingWedge, true, 1, 9, null, 101_000, 95_000, 110_000, PatternState.Forming, null, [])], [new(PatternId.ResistanceTest, false, 30, 30)], 97_500, null),
    ];

    private static MarketView Market() => new(Start, new Dictionary<string, SeriesView>(),
        [new("vix", "stocks", "VIX", "15", "Ruhig, bei 15", 1, new(0.5, "25", "16"), "Erklärung", new(90, 0.7, 0.6, 9, false)), new("debt", "economy", "Schulden", "122 %", "36 Bio. $", null, null, "Erklärung", null)],
        null, new(1000, [new("Groß", "US", 500)]), [new("Ungeprüfte Schlagzeile", "https://x.example", "x", DateTimeOffset.UnixEpoch)], [], false, [], [], []);

    private static string Answer(string directions = "up,sideways,down", string probabilities = "50,30,20") => JsonSerializer.Serialize(new
    {
        summary = "Ruhige Lage.",
        scenarios = directions.Split(',').Zip(probabilities.Split(','), (d, p) => new { direction = d, probability = int.Parse(p), reason = "r", trigger = "t" }),
        drivers = new[] { new { topic = "Zinsen", effect = "good", text = "x" } },
        chart = "c",
        risks = new[] { "r" },
        events = Array.Empty<object>(),
        news = new[] { new { text = "belegt", url = "https://a.example/1" }, new { text = "erfunden", url = "https://b.example/1" }, new { text = "Falle", url = "javascript:alert(1)" } },
    });

    private static AiReport Read(string json) => AiPrompt.Read(new(json, "m", Used, new HashSet<string> { "https://a.example/1", "javascript:alert(1)" }));

    [Fact]
    public void Eingabe_nennt_Kurs_Grundwahrscheinlichkeit_Signale_und_ihre_Verlaesslichkeit()
    {
        var text = AiPrompt.Input(Forecast(), Market(), new(100_000, default, default, [new(90_000, 90_500, 25_000_000, 0)], []), Charts);

        text.Should().Contain("Stand 10.04.2026").And.Contain("Aktuell 100.000 $").And.Contain("120.000 $ am 20.02.2026, Abstand -16,7 %");
        text.Should().Contain("Mehr als 10 % höher: 36 %, mehr als 10 % tiefer: 24 %, dazwischen: 40 %");
        text.Should().Contain("Bisheriges Tief: 80.000 $ am 20.02.2026. Es hält ein Jahr lang in 90 % der Verläufe mit Zyklus und in 30 % ohne.");
        text.Should().Contain("Danach Hoch zwischen 01.03.2029 und 01.01.2030, zu 80 % bei 110.000 $ bis 290.000 $, Mitte 170.000 $.");
        text.Should().Contain("Welle 3 abwärts, Ziel 40.600 $, ungültig ab 125.000 $. Früher Ziel zuerst erreicht: 17 von 20, bei Zufall 60 %");
        text.Should().Contain("4h: Struktur abwärts (tiefere Hochs und Tiefs), endet über 104.000 $. Unterstützung 97.500 $, Widerstand keiner. Anzeichen für einen Boden 2 von 6 (Stretched, Level), für ein Hoch 0 von 6.");
        text.Should().Contain("4h: Boden-Zone 96.000 $ bis 98.000 $, bestätigt.");
        text.Should().Contain("4h: FallingWedge steigend, noch kein Ausbruch, Auslöser 101.000 $, Ziel 110.000 $, ungültig ab 95.000 $. Früher Ziel erreicht:");
        text.Should().Contain("4h: Signal ResistanceTest (fallend). Früher Ziel erreicht:").And.Contain("(gesichert)");
        text.Should().Contain("90.000 $ bis 90.500 $: Long-Positionen über etwa 25 Mio. $");
        text.Should().Contain("VIX: Ruhig, bei 15 (üblich als günstig gelesen) In ähnlicher Lage stand Bitcoin 90 Tage später in 70 % der Fälle höher, sonst in 60 % (9 Phasen, nicht beständig).");
        text.Should().Contain("Schulden: 36 Bio. $ (nur zur Einordnung)").And.Contain("Groß (500)");
        // Schlagzeilen aus dem Nachrichtendienst sind ungeprüfter Fremdtext; die KI sucht selbst.
        text.Should().NotContain("Ungeprüfte Schlagzeile");
    }

    [Fact]
    public void Schema_verbietet_unbekannte_Felder_und_verlangt_alle()
    {
        var schema = JsonDocument.Parse(AiPrompt.Schema).RootElement;
        schema.GetProperty("additionalProperties").GetBoolean().Should().BeFalse();
        schema.GetProperty("required").EnumerateArray().Select(e => e.GetString()).Should().Equal("summary", "scenarios", "drivers", "chart", "risks", "events", "news");
        schema.GetProperty("properties").GetProperty("scenarios").GetProperty("items").GetProperty("properties").GetProperty("direction").GetProperty("enum").GetArrayLength().Should().Be(3);
    }

    [Fact]
    public void Antwort_kommt_in_fester_Reihenfolge_auf_100_Prozent_und_ohne_unbelegte_Adressen()
    {
        var report = Read(Answer("down,up,sideways", "20,50,28"));

        report.Scenarios.Select(s => (s.Direction, s.Probability)).Should().Equal(("up", 51), ("sideways", 29), ("down", 20));
        report.News.Select(n => n.Url).Should().Equal("https://a.example/1", null, null);
        report.News.Should().HaveCount(3, "die Meldung bleibt, nur die Adresse fällt weg");
    }

    [Theory]
    [InlineData("up,up,down", "50,30,20")]
    [InlineData("up,sideways", "50,50")]
    [InlineData("up,sideways,down", "50,30,50")]
    [InlineData("up,sideways,down", "110,-20,10")]
    public void Widerspruechliche_Szenarien_werden_verworfen_und_der_Verbrauch_bleibt_bekannt(string directions, string probabilities) =>
        FluentActions.Invoking(() => Read(Answer(directions, probabilities))).Should().Throw<AiException>().Which.Usage.Should().Be(Used);

    [Theory]
    [InlineData("{\"summary\":\"x\"")]
    [InlineData("{\"summary\":\"x\"}")]
    [InlineData("null")]
    public void Unlesbare_Antwort_wird_verworfen(string json) => FluentActions.Invoking(() => Read(json)).Should().Throw<AiException>();

    [Fact]
    public void Kosten_folgen_der_Preisliste() => Used.CostUsd.Should().Be(4m + 2m + 0.03m);

    [Theory]
    [InlineData(10.1, "up")]
    [InlineData(10, "sideways")]
    [InlineData(-10, "sideways")]
    [InlineData(-10.1, "down")]
    public void Richtung_ab_zehn_Prozent(double change, string expected) => AiPrompt.DirectionOf(change).Should().Be(expected);
}
