using System.Text.Json;
using System.Text.RegularExpressions;
using KryptoSteuer.Application.Ai;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Charting;
using KryptoSteuer.Application.Equities;

namespace KryptoSteuer.Importers.Tests.Ai;

/// <summary>Was zu einer einzelnen Aktie an die KI geht, was von ihrer Antwort bleibt und wie sie zählt.</summary>
public partial class EquityAiPromptTests
{
    private static readonly DateOnly Day = new(2026, 12, 24);
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);
    private static readonly StockForecast Forecast = new([new(7, -5, -3, 3, 5), new(14, -7, -4, 4, 7.5), new(30, -10, -5, 5.5, 11), new(60, -14, -7, 8, 16)], StockOutlook.Records, StockOutlook.StudyStocks, StockOutlook.MeasuredOn, Day);

    private static EquitySheet Sheet(bool bare = false) => new(
        new("muster", "Muster", "MSTR", "USA", "Technologie", 1.2345, 187.65m, 150.12m, Day), NumbersState.Ready, null,
        new([new(CheckId.Growth, 80, null, [new("revenueGrowth", 14.2, 80)]), new(CheckId.Price, 12, null, [new("pe", 41.3, 12)]), new(CheckId.Solid, null, CheckGap.NoNumbers, [])], 1_234_567m, null, []), 77, false, new(true, null), Forecast,
        NumbersState.Ready, bare ? null : new(new(2026, 10, 28), new(2027, 1, 27), null, null, 2, 4, [new(new(2026, 10, 28), -6.4), new(new(2026, 7, 29), 3.1)], 1.8),
        bare ? null : new(180, 1, 9950m, 3, 12_000_000m, 0, 0, 0, [new(new(2026, 12, 1), "Muster Erika", "Vorstand", true, false, 9950m)]),
        bare ? null : new(210, new(2026, 3, 3), Day, 31.4, 8.2, 60.4, 1.62, [new(new(2026, 10, 29), -6.4, 0.3, true), new(new(2026, 8, 12), 9.1, -0.04, false)], new(new(2026, 11, 27), -8.3, -5.1)));

    private static EquityFacts Facts(EquitySheet? sheet = null, AiRecord? record = null) => new(sheet ?? Sheet(),
        [new("1d", 190.9, new(TrendState.Up, 5, 181.36, false), [], [TurnSign.Stretched], null, null, [new(PatternId.FallingWedge, true, 1, 9, null, 192.81, 187.08, 209.99, PatternState.Forming, null, [])], [], 183.26, null)], ChartStudy.Of(ChartKind.Equities), record);

    [Fact]
    public void Eingabe_nennt_Spannen_Anteile_eigene_Tage_und_Einordnung()
    {
        var text = EquityAiPrompt.Input(Facts(record: new("gemini", 6, 4, 5, 0.03, 0.02)));

        text.Should().StartWith("# Muster (MSTR, USA), Stand: Schlusskurs vom 24.12.2026, gerechnet in US-Dollar\n");
        text.Should().Contain("- 30: -10,0 % bis +11,0 % | 80 %\n").And.Contain("- 60: -14,0 % bis +16,0 % | 78 %\n");
        text.Should().Contain("Gesamtmarkt 31 %, Technologie-Aktien 8 %, Firma und Zufall 60 %.").And.Contain("im Mittel +1,6 %.");
        text.Should().Contain("- 2026-10-29: -6,4 % | +0,3 % (nach Geschäftszahlen)\n- 2026-08-12: +9,1 % | 0,0 %\n", "fast nichts ist null und kein doppeltes Vorzeichen");
        text.Should().Contain("Wachstum 80, Bewertung 12.").And.NotContain("Schulden", "ohne Zahlen gibt es keine Einordnung");
        text.Should().Contain("Zuletzt am 28.10.2026, als Nächstes geschätzt um den 27.01.2027. Kursbewegung danach, jüngste zuerst: -6,4 %, +3,1 %. Sonst üblich: 2 %.");
        text.Should().Contain("1 Personen kauften, 3 verkauften.").And.Contain("Von 6 abgelaufenen Spannen enthielten deine 4 den späteren Kurs, die der App 5.");
        text.Should().Contain("1d: FallingWedge steigend, noch kein Ausbruch, Auslöser +1,0 %, Ziel +10,0 %");
        EquityAiPrompt.Input(new(Sheet(true), [], ChartStudy.Of(ChartKind.Equities), null)).Should().NotContain("Geschäftszahlen").And.NotContain("Woher").And.NotContain("Chartanalyse");
    }

    [Fact]
    public void Kurse_Messwerte_Summen_und_Personen_gehen_nie_mit()
    {
        var text = EquityAiPrompt.Input(Facts());

        foreach (var raw in new[] { "187", "150,12", "190", "181", "192", "209", "1,23", "1,2345", "41,3", "14,2", "1234", "9950", "9.950", "12.000", "Erika", "€", "$", "Telegram" }) text.Should().NotContain(raw);
        Decimals().Matches(text).Should().NotBeEmpty().And.OnlyContain(m => text.Substring(m.Index + m.Length, 2) == " %");
    }

    [GeneratedRegex(@"\d+,\d+")]
    private static partial Regex Decimals();

    [Fact]
    public void Der_Auftrag_trennt_Signal_und_Rauschen_und_ist_kuerzer_als_der_fuer_ganze_Maerkte()
    {
        var text = EquityAiPrompt.Instructions;
        foreach (var (id, about) in EquityAiPrompt.Topics) text.Should().Contain($"{id}: {about}");
        text.Should().Contain("Rauschen verändert keine Spanne").And.Contain("Gib keine Empfehlung").And.Contain("nicht nach dem Gesamtmarkt").And.NotContain("{");
        text.Length.Should().BeLessThan(6000);
        JsonDocument.Parse(EquityAiPrompt.Schema).RootElement.GetProperty("properties").GetProperty("factors").GetProperty("items").GetProperty("properties").GetProperty("topic").GetProperty("enum").GetArrayLength().Should().Be(EquityAiPrompt.Topics.Count);
    }

    private static object R(int days, double low, double middle, double high) => new { days, low, middle, high, reason = "r" };

    private static AiReport Read(params object[] ranges) => EquityAiPrompt.Read(new(JsonSerializer.Serialize(new
    {
        summary = "Ruhig.", ranges, signals = Array.Empty<object>(), risks = new[] { "r" }, events = Array.Empty<object>(),
        factors = new[] { new { topic = "trade", effect = "bad", term = "long", text = "x", url = "https://erfunden.example" }, new { topic = "results", effect = "good", term = "short", text = "x", url = "https://a.example/1" }, new { topic = "etf", effect = "bad", term = "short", text = "x", url = "" } },
        moves = new[]
        {
            new { day = "2026-08-12", text = "Neuer Großauftrag.", url = "https://a.example/1" }, new { day = "2026-10-29", text = "Vermutung.", url = "https://erfunden.example" }, new { day = "2026-01-01", text = "Danach fragte niemand.", url = "https://a.example/1" },
        },
        noise = new[] { "Kursziel eines Hauses.", " ", "b", "c", "d" }, validUntil = "2027-01-27", validReason = "Geschäftszahlen",
    }), "m", new(1, 1, 1), null, [new("A", "https://a.example/1")], []), EquityAiPrompt.Ranges(Forecast), [new(2026, 10, 29), new(2026, 8, 12)]);

    [Fact]
    public void Antwort_zaehlt_nur_plausibel_und_belegt()
    {
        var report = Read(R(7, -4, 1, 6), R(14, -4, 20, 30), R(30, -0.1, 0, 0.1), R(90, -9, 0, 9));

        report.Ranges!.Select(r => r.Days).Should().Equal([7], "14 Tage: Mitte außerhalb der App; 30 Tage: unglaubwürdig eng; 90 Tage kennt die App nicht");
        report.Ranges![0].Middle.Should().BeApproximately(101, 1e-9);
        report.Factors!.Select(f => (f.Topic, f.Url)).Should().Equal(("results", "https://a.example/1"), ("trade", null));
        report.Moves!.Should().Equal(new AiMove(new(2026, 8, 12), "Neuer Großauftrag.", "https://a.example/1"));
        report.Noise!.Should().Equal("Kursziel eines Hauses.", "b", "c");
        (report.ValidUntil, report.Corrections!.Count, report.Chart).Should().Be(("2027-01-27", 0, ""));
        FluentActions.Invoking(() => EquityAiPrompt.Read(new("{\"summary\":\"x\"}", "m", new(1, 1, 1), 0.5m, [], []), [], [])).Should().Throw<AiException>().Which.CostUsd.Should().Be(0.5m);
    }

    [Fact]
    public void Die_Korrektur_zaehlt_hoechstens_zur_Haelfte_und_nur_fuer_genannte_Zeitraeume()
    {
        var app = EquityAiPrompt.Ranges(Forecast);
        var analysis = new AiAnalysisView(Guid.Empty, "equities", "muster", Now, "gemini", "m", Day, 100, null, null, new("s", [], [], "", [], [], [], [new(30, app[2].Low * 1.04, 104, app[2].High * 1.04, "r")]), null, app, [], null, [], [], 0);

        var found = AiBlend.Stock(Forecast, analysis, 0.5, Now);

        found.Select(r => r.Days).Should().Equal(30);
        found[0].P10.Should().BeApproximately((0.90 * Math.Sqrt(1.04) - 1) * 100, 1e-9);
        found[0].P90.Should().BeApproximately((1.11 * Math.Sqrt(1.04) - 1) * 100, 1e-9);
        found[0].P25.Should().BeInRange(found[0].P10, found[0].P75);
    }

    [Fact]
    public void Gemessen_wird_im_Verhaeltnis_zum_Tag_der_Analyse()
    {
        SeriesPoint[] closes = [new(new(2026, 12, 1), 50), new(new(2026, 12, 4), 60), new(new(2026, 12, 11), 45)];
        var quote = EquitySubject.QuoteOf(closes);

        quote.Now(new(2026, 12, 6)).Should().Be(75, "am Sonntag gilt der Freitag");
        quote.After(new(2026, 12, 1), 7).Should().Be(120, "am 8.12. gilt noch der Kurs vom 4.12.");
        quote.After(new(2026, 12, 6), 7).Should().BeNull();
        quote.Now(new(2026, 11, 30)).Should().BeNull();
    }
}
