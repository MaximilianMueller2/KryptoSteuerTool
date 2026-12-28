using System.Text.Json;
using KryptoSteuer.Application.Ai;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Charting;
using KryptoSteuer.Application.Market;
using KryptoSteuer.Application.Social;

namespace KryptoSteuer.Importers.Tests.Ai;

/// <summary>Was an die KI geht und was von ihrer Antwort übrig bleibt.</summary>
public class AiPromptTests
{
    private static readonly DateOnly Start = new(2026, 1, 1);
    private static readonly AiUsage Used = new(1_000_000, 100_000, 3);

    /// <summary>Rechnung der App: 80.000 bis 125.000, Mitte 100.000.</summary>
    private static readonly AiRange[] App = [.. AiPrompt.RangeDays.Select(d => new AiRange(d, 80_000, 100_000, 125_000, null))];
    private const string Post = "https://x.com/WatcherGuru/status/1";

    private static ForecastView Forecast()
    {
        double[] band = [.. Enumerable.Repeat(100_000d, 366)];
        return new(new("BTC", "Bitcoin"), Start, [.. Enumerable.Range(0, 100).Select(i => i == 50 ? 120_000d : 100_000d)], [], Start,
            new(Start.AddDays(99), 100_000, [new(OutlookModel.Walk, new(band, band, band, band, band), [new(30, 0.5, 0.2, 0.15, 0.82, 0.55, 400), new(90, 0.55, 0.36, 0.24, 0.8, 0.5, 400), new(365, 0.6, 0.5, 0.3, 0.8, 0.5, 300)], [], [new("money", -0.5, [-0.01, -0.01, -0.01, -0.02, -0.02, -0.03, 0, 0, 0])])],
                new(new(false, Start.AddDays(50), 80_000, new(0.6, 0.9, 0.3), null, new(false, Start, Start.AddDays(50), Start.AddDays(90), 60_000, 70_000, 80_000, 90_000, 95_000)), [new(true, new(2029, 3, 1), new(2029, 8, 1), new(2030, 1, 1), 110_000, 140_000, 170_000, 210_000, 290_000)], []), null, [new(30, 95_000, 90_000, 80_000, 0.5, 0.25, 0.1, 300)])
            {
                Scenarios = [new("months", 365, 0.2, "3", false, [], [new(ScenarioKind.Count, 0.6, 125_000, [new("3", false, 40_600, 35_000, 0.6, Start.AddDays(120), Start.AddDays(150), Start.AddDays(200))])], 0.1, null)],
            },
            []);
    }

    private static readonly ChartSummary[] Charts =
    [
        new("4h", 100_000, new(TrendState.Down, 5, 104_000, false), [TurnSign.Stretched, TurnSign.Level], [], new(false, 10, 13, 20, 96_000, 98_000, 4, 25, null), null,
            [new(PatternId.FallingWedge, true, 1, 9, null, 101_000, 95_000, 110_000, PatternState.Forming, null, [])], [new(PatternId.ResistanceTest, false, 30, 30)], 97_500, null),
    ];

    private static MarketView Market() => new(Start, new Dictionary<string, SeriesView>(),
        [new("vix", "stocks", "VIX", "15", "Ruhig, bei 15", 1, new(0.5, "25", "16"), "Erklärung", new(90, 0.7, 0.6, 9, false)), new("debt", "economy", "Schulden", "122 %", "36 Bio. $", null, null, "Erklärung", null)],
        null, new(1000, [new("Groß", "US", 500)]), [new("Ungeprüfte Schlagzeile", "https://x.example", "x", DateTimeOffset.UnixEpoch)], [], false, [], [], [], []);

    private static string Answer(string directions = "up,sideways,down", string probabilities = "50,30,20", object[]? ranges = null, object[]? zones = null) => JsonSerializer.Serialize(new
    {
        summary = "Ruhige Lage.",
        scenarios = directions.Split(',').Zip(probabilities.Split(','), (d, p) => new { direction = d, probability = int.Parse(p), reason = "r", trigger = "t" }),
        drivers = new[] { new { topic = "Zinsen", effect = "good", text = "x" } },
        chart = "c",
        risks = new[] { "r" },
        events = Array.Empty<object>(),
        ranges = ranges ?? [Range(7), Range(30), Range(90)],
        zones = zones ?? [],
        factors = new[] { Factor("etf", "good", Post), Factor("policy", "unknown", "https://b.example/1"), Factor("etf", "bad", ""), Factor("wetter", "good", ""), Factor("data", "kaufen", "") },
        coins = new[] { Coin("SOL", Post), Coin("SOL", "https://b.example/1"), Coin("ABC", Post) },
        corrections = new[] { new { topic = "Zinsen", app = "a", ai = "b", reason = "r" } },
        signals = new[] { new { name = "Falling Wedge", timeframe = "4h", verdict = "supports", reason = "r" }, new { name = "x", timeframe = "4h", verdict = "kaufen", reason = "r" } },
        news = new[] { new { text = "Beitrag", url = Post }, new { text = "belegt", url = "https://a.example/1" }, new { text = "erfunden", url = "https://b.example/1" }, new { text = "Falle", url = "javascript:alert(1)" } },
    });

    private static object Factor(string topic, string effect, string url) => new { topic, effect, term = "short", text = "x", url };
    private static object Coin(string symbol, string url) => new { symbol, effect = "bad", text = "x", url };
    private static object Range(int days, double low = 85_000, double middle = 102_000, double high = 120_000) => new { days, low, middle, high, reason = "r" };

    private static AiReport Read(string json) => AiPrompt.Read(new(json, "m", Used, 1.5m, [new("A", "https://a.example/1"), new("B", "javascript:alert(1)")], []), App, [Post]);

    [Fact]
    public void Eingabe_nennt_Kurs_Grundwahrscheinlichkeit_Signale_und_ihre_Verlaesslichkeit()
    {
        var text = AiPrompt.Input(Forecast(), Market(), new(100_000, default, default, [new(90_000, 90_500, 25_000_000, 0)], []) { Phase = MarketPhase.Bear, Targets = [new(true, 105_000, 105_500, 1, [0.3, 0.45, 0.62], [0.3, 0.4, 0.5])] }, Charts,
            [new("WatcherGuru", "Watcher.Guru", new(2026, 4, 9, 12, 30, 0, TimeSpan.Zero), "JUST IN:\n\n Meldung " + new string('x', 500), Post)], new("claude", 4, 3, 2, 0.05, 0.08));

        text.Should().Contain("Stand 10.04.2026").And.Contain("Aktuell 100.000 $").And.Contain("120.000 $ am 20.02.2026, Abstand -16,7 %");
        text.Should().Contain("In 7 Tagen: zu 80 % zwischen 100.000 $ und 100.000 $, Mitte 100.000 $.\n");
        text.Should().Contain("Von 4 abgelaufenen Spannen enthielten deine 3 den späteren Kurs, die der App 2. Deine Mitte lag im Schnitt 5 % daneben, die der App 8 %.");
        text.Should().Contain("- @WatcherGuru, 09.04.2026 12:30 UTC, https://x.com/WatcherGuru/status/1: „JUST IN: Meldung xxx").And.Contain("x …“").And.NotContain(new string('x', 401));
        text.Should().Contain("Mehr als 10 % höher: 36 %, mehr als 10 % tiefer: 24 %, dazwischen: 40 %");
        text.Should().Contain("Bisheriges Tief: 80.000 $ am 20.02.2026. Es hält ein Jahr lang in 90 % der Verläufe mit Zyklus und in 30 % ohne.");
        text.Should().Contain("Danach Hoch zwischen 01.03.2029 und 01.01.2030, zu 80 % bei 110.000 $ bis 290.000 $, Mitte 170.000 $.");
        text.Should().Contain("es läuft Welle 3 abwärts: 60 % für Welle 3 fällt auf 40.600 $ bis 35.000 $ (etwa 31.05.2026). Hinfällig ab 125.000 $.");
        text.Should().Contain("4h: Struktur abwärts (tiefere Hochs und Tiefs), endet über 104.000 $. Unterstützung 97.500 $, Widerstand keiner. Anzeichen für einen Boden 2 von 6 (Stretched, Level), für ein Hoch 0 von 6.");
        text.Should().Contain("4h: Boden-Zone 96.000 $ bis 98.000 $, bestätigt.");
        text.Should().Contain("4h: FallingWedge steigend, noch kein Ausbruch, Auslöser 101.000 $, Ziel 110.000 $, ungültig ab 95.000 $. Früher Ziel erreicht:");
        text.Should().Contain("4h: Signal ResistanceTest (fallend). Früher Ziel erreicht:").And.Contain("(gesichert)");
        text.Should().Contain("Marktphase: Bärenmarkt.").And.Contain("über dem Kurs (Shorts): 105.000 $ bis 105.500 $. Chance, erreicht zu werden: 7 Tage 30 %, 14 Tage 45 %, 30 Tage 62 %.");
        text.Should().Contain("Schon eingerechnet, Verschiebung der Mitte auf ein Jahr: Geldpolitik, Fed-Bilanz und Dollar -3,0 %.");
        text.Should().Contain("90.000 $ bis 90.500 $: Long-Positionen über etwa 25 Mio. $");
        text.Should().Contain("VIX: Ruhig, bei 15 (üblich als bullish gelesen) In ähnlicher Lage stand Bitcoin 90 Tage später in 70 % der Fälle höher, sonst in 60 % (9 Phasen, nicht beständig).");
        text.Should().Contain("Schulden: 36 Bio. $ (nur zur Einordnung)").And.Contain("Groß (500)");
        // Schlagzeilen aus dem Nachrichtendienst sind ungeprüfter Fremdtext; die KI sucht selbst.
        text.Should().NotContain("Ungeprüfte Schlagzeile");
    }

    [Fact]
    public void Schema_verbietet_unbekannte_Felder_und_verlangt_alle()
    {
        var schema = JsonDocument.Parse(AiPrompt.Schema).RootElement;
        schema.GetProperty("additionalProperties").GetBoolean().Should().BeFalse();
        schema.GetProperty("required").EnumerateArray().Select(e => e.GetString()).Should().Equal("summary", "ranges", "zones", "corrections", "signals", "scenarios", "drivers", "factors", "coins", "chart", "risks", "events", "news", "validUntil", "validReason");
        schema.GetProperty("properties").GetProperty("scenarios").GetProperty("items").GetProperty("properties").GetProperty("direction").GetProperty("enum").GetArrayLength().Should().Be(3);
    }

    [Fact]
    public void Auftrag_verlangt_jedes_Thema_das_die_App_nicht_messen_kann_und_nennt_die_anderen_Coins()
    {
        foreach (var (id, about) in AiPrompt.Topics) AiPrompt.Instructions.Should().Contain($"{id}: {about}");
        AiPrompt.Instructions.Should().Contain("Token Unlocks").And.Contain("ETH, ").And.Contain("SHIB").And.NotContain("{topics}").And.NotContain("{coins}");
    }

    [Fact]
    public void Befunde_je_Thema_einmal_in_fester_Reihenfolge_Coins_nur_mit_geprueftem_Beleg()
    {
        var report = Read(Answer());

        report.Factors!.Select(f => (f.Topic, f.Effect, f.Url)).Should().Equal(("policy", "unknown", null), ("etf", "good", Post));
        report.Coins.Should().ContainSingle().Which.Symbol.Should().Be("SOL");
    }

    [Fact]
    public void Antwort_kommt_in_fester_Reihenfolge_auf_100_Prozent_und_ohne_unbelegte_Adressen()
    {
        var report = Read(Answer("down,up,sideways", "20,50,28"));

        report.Scenarios.Select(s => (s.Direction, s.Probability)).Should().Equal(("up", 51), ("sideways", 29), ("down", 20));
        report.News.Select(n => n.Url).Should().Equal(Post, "https://a.example/1", null, null);
        report.News.Should().HaveCount(4, "die Meldung bleibt, nur die Adresse fällt weg");
    }

    [Fact]
    public void Korrekturen_Urteile_und_Spannen_kommen_an_unbekannte_Urteile_nicht()
    {
        var report = Read(Answer());

        report.Ranges!.Select(x => (x.Days, x.Low, x.Middle, x.High)).Should().Equal((7, 85_000, 102_000, 120_000), (30, 85_000, 102_000, 120_000), (90, 85_000, 102_000, 120_000));
        report.Corrections.Should().ContainSingle().Which.App.Should().Be("a");
        report.Signals.Should().ContainSingle().Which.Name.Should().Be("Falling Wedge");
    }

    [Theory]
    [InlineData(85_000, 130_000, 140_000)] // Mitte außerhalb der Rechnung
    [InlineData(99_000, 100_000, 101_000)] // unglaubwürdig eng
    [InlineData(20_000, 100_000, 300_000)] // unglaubwürdig weit
    [InlineData(120_000, 100_000, 85_000)] // vertauscht
    [InlineData(-1, 100_000, 120_000)]
    public void Unplausible_Spannen_fallen_weg_der_Rest_bleibt(double low, double middle, double high) =>
        Read(Answer(ranges: [Range(7), Range(30, low, middle, high), Range(90), Range(400)])).Ranges!.Select(x => x.Days).Should().Equal(7, 90);

    [Fact]
    public void Kursbereiche_liegen_nahe_am_oder_unter_dem_Kurs_und_sind_eng()
    {
        static object Zone(double low, double high) => new { low, high, reason = "r" };
        var zones = Read(Answer(zones: [Zone(60_000, 70_000), Zone(90_000, 95_000), Zone(50_000, 90_000), Zone(130_000, 140_000), Zone(20_000, 25_000), Zone(80_000, 70_000)])).Zones!;
        zones.Select(z => (z.Low, z.High)).Should().Equal((90_000, 95_000), (60_000, 70_000));
    }

    [Fact]
    public void Eingabe_nennt_Kaufzonen_und_tiefe_Kurse_mit_ihrer_Chance()
    {
        var buy = new BuyView("realized", 80_000, BuyTrust.Good, -1, [new(70_000, 82_000, 0.1, 300, 4, 0.98, 0.9, -0.1, [0.2, 0.45]), new(null, 70_000, 0.05, 0, 0, 0, 0, 0, [0.05, 0.2])], new(300, 4, 0.98, 0.9), null, 0.7, 0.5, [], Start);
        var text = AiPrompt.Input(Forecast() with { Buy = buy }, Market(), null, Charts, [], null);
        text.Should().Contain("Vergleichswert: Realized Price 80.000 $. Über 82.000 $ beginnt keine Kaufzone. Heute in keiner Zone.");
        text.Should().Contain("Zone 1, 70.000 $ bis 82.000 $, so günstig war höchstens 10 % der Tage: ein Jahr später höher an 98 % der Tage, Mitte +90,0 %, sonst 70 % und +50,0 % (4 getrennte Phasen). Erreicht in 90 Tagen mit 20 %, 365 Tagen mit 45 %.");
        text.Should().Contain("Zone 2, unter 70.000 $, so günstig war höchstens 5 % der Tage: ohne frühere Fälle.");
        text.Should().Contain("Bis in 30 Tagen mindestens einmal erreicht: 95.000 $ mit 50 %, 90.000 $ mit 25 %, 80.000 $ mit 10 % Chance.");
    }

    [Fact]
    public void Doppelte_Zeitraeume_sind_nicht_eindeutig_und_fallen_weg() => Read(Answer(ranges: [Range(7), Range(7), Range(30)])).Ranges!.Select(x => x.Days).Should().Equal(30);

    [Theory]
    [InlineData("up,up,down", "50,30,20")]
    [InlineData("up,sideways", "50,50")]
    [InlineData("up,sideways,down", "50,30,50")]
    [InlineData("up,sideways,down", "110,-20,10")]
    public void Widerspruechliche_Szenarien_werden_verworfen_und_der_Verbrauch_bleibt_bekannt(string directions, string probabilities) =>
        FluentActions.Invoking(() => Read(Answer(directions, probabilities))).Should().Throw<AiException>().Which.CostUsd.Should().Be(1.5m);

    [Theory]
    [InlineData("{\"summary\":\"x\"")]
    [InlineData("{\"summary\":\"x\"}")]
    [InlineData("null")]
    public void Unlesbare_Antwort_wird_verworfen(string json) => FluentActions.Invoking(() => Read(json)).Should().Throw<AiException>();

    [Theory]
    [InlineData(10.1, "up")]
    [InlineData(10, "sideways")]
    [InlineData(-10, "sideways")]
    [InlineData(-10.1, "down")]
    public void Richtung_ab_zehn_Prozent(double change, string expected) => AiPrompt.DirectionOf(change).Should().Be(expected);

    [Fact]
    public void Der_naechste_Termin_gilt_nur_als_echtes_Datum()
    {
        string With(string until) => Answer().Replace("\"chart\":\"c\"", $"\"chart\":\"c\",\"validUntil\":\"{until}\",\"validReason\":\"Fed-Sitzung\"", StringComparison.Ordinal);
        var report = Read(With("2027-01-27"));
        (report.ValidUntil, report.ValidReason).Should().Be(("2027-01-27", "Fed-Sitzung"));
        (Read(With("bald")).ValidUntil, Read(With("")).ValidReason).Should().Be((null, null));
        AiPrompt.Schema.Should().Contain("validUntil");
        AiPrompt.Instructions.Should().Contain("Momentane Unsicherheit");
    }
}
