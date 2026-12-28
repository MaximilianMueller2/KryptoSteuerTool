using System.Text.Json;
using System.Text.RegularExpressions;
using KryptoSteuer.Application.Ai;
using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Charting;
using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Importers.Tests.Ai;

/// <summary>Was bei Aktienmärkten und Rohstoffen an die KI geht, was von ihrer Antwort bleibt und wie sie zählt.</summary>
public partial class AssetAiPromptTests
{
    private static readonly DateOnly Day = new(2026, 12, 24);
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);
    private static readonly AiTarget Gold = AiTarget.Of("commodities", "gold")!;

    /// <summary>Verschiebt und streckt eine Spanne mit Mitte 0, damit sich die Einrechnung nachrechnen lässt.</summary>
    private static OutlookRange Range(double shift = 0, double scale = 1) => new(Math.Exp(shift - 0.2 * scale) - 1, Math.Exp(shift - 0.1 * scale) - 1, Math.Exp(shift) - 1, Math.Exp(shift + 0.1 * scale) - 1, Math.Exp(shift + 0.2 * scale) - 1, 0.5, 0.3, 0.3);

    private static AssetForecast Forecast(params int[] shown) => new(Day, 0, 0.21, 0.16, null,
        [.. AssetOutlook.Horizons.Select(m => shown.Contains(m) ? new OutlookHorizon(m, HorizonState.Shown, Range(), new(0.81, 0.8, 24, 2004, 0.05, 0.06, 0.4)) : new OutlookHorizon(m, HorizonState.Unsure, null, null))],
        [new(3, -0.04, -0.08, -0.13, 0.5, 0.25, 0.1)]) { Corrected = (_, shift, scale) => Range(shift, scale) };

    /// <summary>Ein Kurs je Tag seit zwei Jahren; der heutige und der höchste sind auffällige Zahlen.</summary>
    private static AssetOutlookView View(params int[] shown)
    {
        int[] days = [.. Enumerable.Range(0, 731)];
        double[] closes = [.. days.Select(d => d == 730 ? 3777.7 : d == 700 ? 4321.5 : 3500.5)];
        return new("gold", "Gold", "Fonds mit Goldbarren", "Edelmetalle", false, "EUR", "Unze", 3777.7, Day.AddDays(-730), days, closes, Forecast(shown), null);
    }

    private static AssetFacts Facts(AssetOutlookView? view = null, AiRecord? record = null) => new(
        Gold, view ?? View(1, 3, 12), ["above-200", "rsi-high"],
        [new("above-200", "ma200", true, null, SignalVerdict.Helped, [new(1990, 2010, 10, 8, 3, 9), new(2011, 2025, 10, 9, 2, 8)]), new("rsi-high", "rsi", false, 70, SignalVerdict.Useless, []), new("rsi-low", "rsi", true, 30, SignalVerdict.Useless, [])],
        new("gold", "Gold", [new("realYield", Day, [0], [1.8765], 72), new("dollar", Day, [0], [103.4567], null)], [new("real-high", "realPrice", false, 50, SignalVerdict.Helped, [new(1975, 1999, 12, 3, -4, 6), new(2000, 2025, 12, 2, -5, 7)])],
            [new("real-high", 3, 4)], ["real-high"], [], null, null, []),
        [new("1d", 3790.9, new(TrendState.Up, 5, 3601.36, false), [], [TurnSign.Stretched], null, new(true, 1, 2, 3, 3866.72, 3904.63, 4, null, null), [new(PatternId.FallingWedge, true, 1, 9, null, 3828.81, 3715.08, 4169.99, PatternState.Forming, null, [])], [], 3639.26, null)],
        ChartStudy.Of(ChartKind.Commodities), [.. MarketCalendar.Upcoming(new(2027, 1, 2)).Kinds.Where(k => k.Assets.Contains("gold"))], record);

    [Fact]
    public void Eingabe_nennt_Veraenderungen_Einstufungen_und_Trefferquoten()
    {
        var text = AssetAiPrompt.Input(Facts(record: new("claude", 6, 4, 5, 0.03, 0.02)));

        text.Should().StartWith("# Gold (Fonds mit Goldbarren), Stand: Schlusskurs vom 24.12.2026, gerechnet in Euro\n");
        text.Should().Contain("Veränderung in 3 Monaten: +7,9 %").And.Contain("Veränderung in 1 Jahr: +7,9 %").And.NotContain("3 Jahren");
        text.Should().Contain("Abstand zum höchsten Stand der letzten fünf Jahre: -12,6 %").And.Contain("Schwankung zuletzt 21 % im Jahr, üblich 16 %.");
        text.Should().Contain("In 1 Jahr (months 12): zu 80 % zwischen -18,1 % und +22,1 %, Mitte +0,0 %.").And.Contain("in 81 % der Fälle in der 80-%-Spanne (24 getrennte Zeiträume seit 2004)");
        text.Should().NotContain("months 6").And.NotContain("months 24", "gesperrte und lange Zeiträume gehen nicht mit");
        text.Should().Contain("Über dem 200-Day MA: gilt als gutes Zeichen, half in beiden geprüften Zeiträumen (1990 bis 2010 im Jahr danach +3,0 % gegenüber sonst, 2011 bis 2025 im Jahr danach +2,0 % gegenüber sonst).");
        text.Should().Contain("RSI über 70: gilt als Warnung, half früher nicht.").And.NotContain("RSI unter 30", "es besteht gerade nicht");
        text.Should().Contain("Real Price mehr als 50 % über dem Zehnjahresschnitt").And.Contain("Bei diesem Wert kam es bisher umgekehrt.");
        text.Should().Contain("Real Yield: höher als an 72 % der Zeit davor.");
        text.Should().Contain("1d: Struktur aufwärts (höhere Hochs und Tiefs), endet unter -5,0 %. Unterstützung bei -4,0 %, Widerstand keiner.");
        text.Should().Contain("1d: Top-Zone +2,0 % bis +3,0 %, noch nicht bestätigt.").And.Contain("1d: FallingWedge steigend, noch kein Ausbruch, Auslöser bei +1,0 %, Ziel +10,0 %, ungültig ab -2,0 %.");
        text.Should().Contain("Von 6 abgelaufenen Spannen enthielten deine 4 den späteren Kurs, die der App 5.");
        text.Should().Contain("Feste Termine");
    }

    [Fact]
    public void Rohdaten_gehen_nie_mit()
    {
        var text = AssetAiPrompt.Input(Facts());

        // Kurse der Reihe und der Kerzen, Messwerte, Preise, Beiträge.
        text.Should().NotMatchRegex(@"\d\.\d{3}(?!\d)", "kein Kurs mit Tausenderpunkt");
        foreach (var raw in new[] { "3777", "3500", "4321", "3790", "3601", "3866", "1,87", "1.87", "103", "€", "$", "Unze", "Punkte", "Telegram", "t.me", "x.com" }) text.Should().NotContain(raw);
        // Jede Zahl mit Nachkommastelle ist ein Prozentwert.
        Decimals().Matches(text).Should().NotBeEmpty().And.OnlyContain(m => text.Substring(m.Index + m.Length, 2) == " %");
    }

    [GeneratedRegex(@"\d+,\d+")]
    private static partial Regex Decimals();

    [Theory]
    [InlineData(AssetClass.Stocks, 11)]
    [InlineData(AssetClass.Commodities, 8)]
    public void Jede_Klasse_hat_ihren_eigenen_Auftrag(AssetClass kind, int topics)
    {
        AssetAiPrompt.TopicsOf(kind).Should().HaveCount(topics);
        var text = AssetAiPrompt.InstructionsOf(kind);
        foreach (var (id, about) in AssetAiPrompt.TopicsOf(kind)) text.Should().Contain($"{id}: {about}");
        text.Should().NotContain("{").And.NotContain("Bitcoin").And.Contain("Gib keine Empfehlung");
        var schema = JsonDocument.Parse(AssetAiPrompt.SchemaOf(kind)).RootElement;
        schema.GetProperty("properties").GetProperty("factors").GetProperty("items").GetProperty("properties").GetProperty("topic").GetProperty("enum").GetArrayLength().Should().Be(topics);
        schema.GetProperty("properties").TryGetProperty("scenarios", out _).Should().BeFalse();
    }

    private static object R(int months, double low, double middle, double high) => new { months, low, middle, high, reason = "r" };

    private static AiReport Read(params object[] ranges) => AssetAiPrompt.Read(AssetClass.Commodities, new(JsonSerializer.Serialize(new
    {
        summary = "Ruhige Lage.", ranges, corrections = Array.Empty<object>(), signals = Array.Empty<object>(), chart = "c", risks = new[] { "r" }, events = Array.Empty<object>(),
        factors = new[] { new { topic = "dollar", effect = "good", term = "long", text = "x", url = "https://a.example/1" }, new { topic = "supply", effect = "bad", term = "short", text = "x", url = "https://erfunden.example" }, new { topic = "etf", effect = "bad", term = "short", text = "x", url = "" } },
        news = new[] { new { text = "belegt", url = "https://a.example/1" } }, validUntil = "2027-01-27", validReason = "Fed-Sitzung",
    }), "m", new(1, 1, 1), 0.5m, [new("A", "https://a.example/1")], []), AssetAiPrompt.Ranges(Forecast(1, 3, 12)));

    [Fact]
    public void Antwort_zaehlt_nur_fuer_Zeitraeume_die_die_App_zeigt()
    {
        var report = Read(R(1, -15, 2, 18), R(3, -10, 40, 60), R(6, -15, 2, 18), R(12, -19, 1, 22), R(24, -15, 2, 18));

        report.Ranges!.Select(r => r.Days).Should().Equal([30, 365], "3 Monate: Mitte außerhalb der App; 6 Monate: gesperrt; 24 Monate: zu lang");
        report.Ranges![0].Middle.Should().BeApproximately(102, 1e-9);
        report.Factors!.Select(f => (f.Topic, f.Url)).Should().Equal(("supply", null), ("dollar", "https://a.example/1"));
        (report.Scenarios.Count, report.Zones, report.Coins, report.ValidUntil).Should().Be((0, null, null, "2027-01-27"));
    }

    [Theory]
    [InlineData(-120, 0, 20)] // unter null
    [InlineData(-1, 0, 1)] // unglaubwürdig eng
    [InlineData(-60, 0, 150)] // unglaubwürdig weit
    public void Unplausible_Spannen_fallen_weg(double low, double middle, double high) => Read(R(1, low, middle, high)).Ranges.Should().BeEmpty();

    [Fact]
    public void Unvollstaendige_Antwort_wird_verworfen() =>
        FluentActions.Invoking(() => AssetAiPrompt.Read(AssetClass.Stocks, new("{\"summary\":\"x\"}", "m", new(1, 1, 1), 0.5m, [], []), [])).Should().Throw<AiException>().Which.CostUsd.Should().Be(0.5m);

    private static AiAnalysisView Analysis(double ageDays, params int[] months)
    {
        var app = AssetAiPrompt.Ranges(Forecast(1, 3, 6, 12));
        return new(Guid.Empty, "commodities", "gold", Now.AddDays(-ageDays), "claude", "m", Day, 100, null, null,
            new("s", [], [], "", [], [], [], [.. app.Where(r => months.Contains(AssetAiPrompt.MonthsOf(r.Days))).Select(r => new AiRange(r.Days, 110 * Math.Exp(-0.1), 110, 110 * Math.Exp(0.1), "r"))]), null, app, [], null, [], [], 0);
    }

    [Fact]
    public void Eingerechnet_wird_je_Zeitraum_und_nie_in_gesperrte()
    {
        var found = AiBlend.Horizons(Forecast(1, 3, 12, 24), Analysis(0, 1, 6, 12), 0.5, Now);

        found.Select(h => h.Months).Should().Equal([1, 12], "3 Monate: die KI nannte nichts; 6 Monate: die App zeigt sie nicht mehr; 24 Monate prüft die KI nie");
        found[1].Range!.Mid.Should().BeApproximately(Math.Sqrt(1.1) - 1, 1e-9, "zur Hälfte gezählt");
        Math.Log((1 + found[1].Range!.High) / (1 + found[1].Range!.Low)).Should().BeApproximately(0.4 * 0.75, 1e-9, "halb so breit, zur Hälfte gezählt");
    }

    [Fact]
    public void Verlaesst_der_Kurs_die_Spanne_fuer_einen_Monat_zaehlt_die_Analyse_nicht_mehr()
    {
        AiBlend.Judge(Analysis(2, 1), null, 100, Now).State.Should().Be(AiFreshness.Active);
        AiBlend.Judge(Analysis(2, 1), null, 81, Now).Should().Be((AiFreshness.Moved, 0));
        AiBlend.Judge(Analysis(7, 1), null, 100, Now).Should().Be((AiFreshness.Old, 0));
    }

    [Fact]
    public void Gemessen_wird_im_Verhaeltnis_zum_Tag_der_Analyse_und_erst_wenn_der_Monat_um_ist()
    {
        // Montags bis freitags, jeden Handelstag 1 höher; heute steht der Index auf 100.
        var start = new DateOnly(2026, 1, 1);
        int[] days = [.. Enumerable.Range(0, 200).Where(d => start.AddDays(d).DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))];
        double[] raw = [.. days.Select((_, i) => 100.0 + i)];
        var view = View(1) with { Start = start, Days = days, Closes = [.. raw.Select(c => c / raw[^1] * 100)], Outlook = Forecast(1) with { Day = start.AddDays(days[^1]) } };
        var quote = AssetSubject.QuoteOf(view);
        double At(DateOnly day) => raw[Array.FindLastIndex(days, d => d <= day.DayNumber - start.DayNumber)];

        var from = new DateOnly(2026, 1, 28);
        quote.After(from, 30).Should().BeApproximately(At(new(2026, 2, 28)) / At(from) * 100, 1e-9, "der 28.02. ist ein Samstag, es gilt der Freitag");
        quote.Now(from).Should().BeApproximately(raw[^1] / At(from) * 100, 1e-9);
        quote.After(view.Outlook.Day.AddDays(-10), 30).Should().BeNull();
        quote.Now(start.AddDays(-1)).Should().BeNull();
    }

    [Fact]
    public void Monatswerte_werden_mit_dem_richtigen_Monat_verglichen()
    {
        var start = new DateOnly(2026, 1, 1);
        DateOnly[] months = [.. Enumerable.Range(0, 8).Select(start.AddMonths)];
        var view = View(3) with { Monthly = true, Start = start, Days = [.. months.Select(m => m.DayNumber - start.DayNumber)], Closes = [100, 101, 102, 103, 104, 105, 106, 107], Outlook = Forecast(3) with { Day = months[^1] } };
        AssetSubject.QuoteOf(view).After(months[0], 90).Should().BeApproximately(103, 1e-9, "drei Monate nach Januar ist April, auch wenn 90 Tage im März enden");
        AssetSubject.QuoteOf(view).After(months[0], 180).Should().BeApproximately(106, 1e-9);
    }

    [Fact]
    public void Werte_heissen_wie_in_den_Adressen()
    {
        AiTarget.Of(null, null).Should().Be(AiTarget.Bitcoin);
        AiTarget.Of("crypto", "btc").Should().Be(AiTarget.Bitcoin);
        (Gold.Kind, Gold.Id, Gold.Name).Should().Be(("commodities", "gold", "Gold"));
        foreach (var (kind, id) in new[] { ("crypto", "ETH"), ("stocks", "gold"), ("stocks", null), (null, "gold"), ("anderes", "gold") }) AiTarget.Of(kind, id).Should().BeNull();
    }

    [Fact]
    public void Jedes_Signal_hat_einen_Namen()
    {
        var signals = new[] { AssetClass.Stocks, AssetClass.Commodities }.SelectMany(k => SignalRecords.Of(k, false).Concat(SignalRecords.Of(k, true))).Concat(FactorSignals.Stocks.Concat(FactorSignals.Goods).Select(s => s.Signal));
        foreach (var s in signals)
        {
            SignalNames.Of(new(s.Id, s.Indicator, s.Up, s.Level, SignalVerdict.Thin, [])).Should().NotBeEmpty();
        }
    }
}
