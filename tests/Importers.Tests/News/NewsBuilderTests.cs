using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Charting;
using KryptoSteuer.Application.News;
using KryptoSteuer.Application.Social;

namespace KryptoSteuer.Importers.Tests.News;

/// <summary>Alle Meldungen und Kurse sind erfunden.</summary>
public sealed class NewsBuilderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 12, 30, 0, TimeSpan.Zero);
    private static readonly IReadOnlyDictionary<string, IReadOnlyList<Candle>> NoPrices = new Dictionary<string, IReadOnlyList<Candle>>();

    private static PostView Post(double hoursAgo, string text, string name = "Kanal A") => new(name.Replace(" ", ""), name, Now.AddHours(-hoursAgo), text, $"https://t.me/{name.Replace(" ", "")}/{hoursAgo}");

    [Fact]
    public void Melden_zwei_Kanaele_dasselbe_steht_nur_die_erste_Nachricht_da()
    {
        var items = NewsBuilder.Items(
        [
            Post(1, "Bitcoin just dropped below $48,000 as President announced US military strike on island.", "Kanal B"),
            Post(1.5, "JUST IN: Bitcoin falls under $48,000 after President announces US military strike on island."),
            Post(5, "BREAKING: Bitcoin reclaims $50,000"),
        ], NoPrices, Now);

        items.Select(i => i.Title).Should().Equal("Bitcoin falls under $48,000 after President announces US military strike on island.", "Bitcoin reclaims $50,000");
        items[0].Also.Should().Equal("Kanal B");
        items[0].IsNews.Should().BeTrue();
        items[1].Also.Should().BeEmpty();
    }

    [Fact]
    public void Ein_Kanal_verliert_keine_aehnlich_klingende_Meldung()
    {
        const string crude = "BREAKING: US crude stock change actual 8.1M, forecast 2.2M", gasoline = "BREAKING: US gasoline stock change actual 1.4M, forecast 2.2M";
        NewsBuilder.Items([Post(1, gasoline), Post(1.1, crude)], NoPrices, Now).Should().HaveCount(2, "es sind zwei verschiedene Zahlen");
        NewsBuilder.Items([Post(1, crude + " https://news.example/a"), Post(1.1, crude)], NoPrices, Now).Should().ContainSingle("dieselbe Meldung noch einmal, nur mit Verweis");
    }

    [Fact]
    public void Vorgang_aus_mehreren_Kanaelen_steht_einmal_da_und_die_schnellste_Meldung_oben()
    {
        IReadOnlyList<NewsItem> items = NewsBuilder.Items(
        [
            Post(1, "BREAKING: Island leader says ready to talk after military strikes", "Kanal B"),
            Post(2, "JUST IN: Solana falls after military strikes on island harbour", "Kanal C"),
            Post(3, "BREAKING: Military strikes hit island harbour overnight"),
            Post(4, "JUST IN: Chipmaker unveils factory plan", "Kanal B"),
        ], NoPrices, Now);
        items.Should().HaveCount(4);

        var stories = NewsBuilder.Stories(items);
        stories.Select(s => s.Title).Should().Equal("Military strikes hit island harbour overnight", "Chipmaker unveils factory plan");
        stories[0].More.Select(m => m.Name).Should().Equal("Kanal C", "Kanal B");
        stories[0].Coins.Should().Equal("SOL");
        stories[1].More.Should().BeEmpty();
        NewsBuilder.Balance(items, Now).Bad.Should().Be(3, "gezählt wird weiter jede einzeln");
    }

    [Fact]
    public void Meinungen_haengen_an_keiner_Nachricht()
    {
        var items = NewsBuilder.Items([Post(1, "Military strikes on island harbour will move Bitcoin, trust me", "Kanal B"), Post(2, "BREAKING: Military strikes hit island harbour")], NoPrices, Now);
        NewsBuilder.Stories(items).Should().HaveCount(2);
    }

    [Fact]
    public void Eine_Meinung_davor_verdraengt_die_Nachricht_nicht()
    {
        var items = NewsBuilder.Items([Post(1, "JUST IN: Federal Reserve cuts interest rates today by surprise."), Post(2, "Federal Reserve cuts interest rates today by surprise, mark my words.", "Kanal B")], NoPrices, Now);
        items.Should().HaveCount(2);
        items[0].IsNews.Should().BeTrue();
    }

    [Fact]
    public void Kursbewegung_zaehlt_ab_der_Minute_der_Meldung()
    {
        // 9 Uhr: 100 auf 110; danach 110 auf 99 (läuft seit 12 Uhr).
        Candle C(int hour, double open, double close) => new(new(2026, 12, 20, hour, 0, 0, TimeSpan.Zero), open, Math.Max(open, close), Math.Min(open, close), close, 1);
        var prices = new Dictionary<string, IReadOnlyList<Candle>> { ["BTC"] = [C(9, 100, 110), C(10, 110, 110), C(11, 110, 110), C(12, 110, 99)] };
        double? Move(double hoursAgo, string text = "JUST IN: Fed cuts interest rates.") => NewsBuilder.Items([Post(hoursAgo, text)], prices, Now)[0].Move?.Percent;

        Move(3).Should().BeApproximately((99 / 105d - 1) * 100, 1e-9);
        Move(1.5).Should().BeApproximately(-10, 1e-9);
        Move(0.25).Should().BeApproximately((99 / 104.5 - 1) * 100, 1e-9);
        Move(10).Should().BeNull("vor der ersten Kerze ist kein Kurs bekannt");
        Move(3, "JUST IN: Solana ETF approved.").Should().BeNull("für Solana fehlen Kurse; Bitcoin wäre der falsche");
    }

    [Fact]
    public void Bilanz_zaehlt_nur_Nachrichten_der_letzten_zwei_Tage()
    {
        var items = NewsBuilder.Items(
            [Post(1, "JUST IN: Fed cuts interest rates."), Post(2, "BREAKING: Missiles hit harbour."), Post(3, "JUST IN: Robot wins marathon."), Post(4, "Fed rate cuts are coming, trust me."), Post(5, "JUST IN: Bitcoin hits $51,000"), Post(50, "JUST IN: War breaks out.")], NoPrices, Now);
        NewsBuilder.Balance(items, Now).Should().Be(new NewsBalance(1, 1, 1));
    }

    [Fact]
    public void Je_abgeschlossenem_Tag_bleibt_eine_gedaempfte_Zahl()
    {
        var items = NewsBuilder.Items([Post(1, "JUST IN: War breaks out."), Post(20, "JUST IN: Fed cuts interest rates."), Post(21, "JUST IN: ECB lowers rates."), Post(50, "JUST IN: Bitcoin hits $51,000"), Post(29 * 24, "JUST IN: Missiles hit harbour.")], NoPrices, Now);
        NewsBuilder.Days(items, new(2026, 12, 20)).Should().Equal(new SeriesPoint(new(2026, 12, 18), 0), new SeriesPoint(new(2026, 12, 19), 0.5m));
    }

    [Fact]
    public void Treffer_misst_sich_am_Tag_danach()
    {
        var start = new DateOnly(2026, 12, 1);
        SeriesPoint D(int day, decimal value) => new(new(2026, 12, day), value);
        // 1.→2. steigt, 2.→3. fällt, 3.→4. steigt, 5. läuft noch.
        var record = NewsBuilder.Record([D(1, 0.5m), D(2, 0.3m), D(3, 0), D(4, 0.5m)], start, [100, 110, 105, 107, 120]);
        (record.Since, record.Days, record.Cases, record.Hits).Should().Be((start, 4, 2, 1));
        NewsBuilder.Record([], start, []).Should().Be(new NewsRecord(null, 0, 0, 0, OutlookDrivers.NewsDays));
    }

    [Fact]
    public void Nach_aehnlichen_Spruengen_zeigt_die_App_was_folgte()
    {
        // Ruhige Tage, alle 40 Tage ein Sturz um 10 %, danach zwei Tage Erholung.
        var closes = new List<double> { 100 };
        for (var i = 1; i < 2000; i++) closes.Add(closes[^1] * ((i % 40) switch { 0 => 0.9, 1 or 2 => 1.05, _ => i % 2 == 0 ? 1.004 : 0.997 }));
        var fall = MoveAftermath.Calculate("BTC", closes, -9)!;
        fall.From.Should().Be(2.5);
        fall.Cases.Should().BeInRange(45, 50);
        fall.After.Select(a => a.Days).Should().Equal(1, 7, 30);
        fall.After[0].Up.Should().Be(1);
        fall.After[0].Usual.Should().BeInRange(0.4, 0.6);

        var calm = MoveAftermath.Calculate("BTC", closes, 0.2)!;
        (calm.Cases, calm.After.Count).Should().Be((0, 0));
        MoveAftermath.Calculate("BTC", [1, 2, 3], 5).Should().BeNull();
    }

    [Fact]
    public void Nachrichtenlage_geht_erst_nach_einem_Jahr_und_nur_aktuell_in_die_Prognose_ein()
    {
        var start = new DateOnly(2022, 1, 1);
        double[] closes = [.. Enumerable.Range(0, 1800).Select(i => 100 + 10 * Math.Sin(i / 30d))];
        double Today(int days, int gap)
        {
            var last = start.AddDays(closes.Length - 1 - gap);
            var points = Enumerable.Range(0, days).Select(i => new SeriesPoint(last.AddDays(i - days + 1), i % 3 == 0 ? 0.5m : -0.2m)).ToArray();
            return OutlookDrivers.ForBitcoin(closes, start, new Dictionary<string, IReadOnlyList<SeriesPoint>> { ["news-balance"] = points }).Single(d => d.Id == OutlookDrivers.News).Columns[0][^1];
        }

        Today(300, 1).Should().Be(double.NaN);
        Today(700, 30).Should().Be(double.NaN);
        double.IsFinite(Today(700, 1)).Should().BeTrue();
    }
}
