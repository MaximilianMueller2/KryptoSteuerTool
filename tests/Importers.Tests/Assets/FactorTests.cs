using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;
using KryptoSteuer.Application.Risk;

namespace KryptoSteuer.Importers.Tests.Assets;

public class FactorTests
{
    private static readonly DateOnly First = new(1957, 1, 1), Today = new(2026, 12, 28);
    private const int Count = (2026 - 1957) * 12 + 12;

    private static IReadOnlyList<SeriesPoint> Months(Func<int, double> of, int until = Count, int step = 1) =>
        [.. Enumerable.Range(0, until).Where(i => i % step == 0).Select(i => new SeriesPoint(First.AddMonths(i), (decimal)of(i)))];
    private static IReadOnlyList<SeriesPoint> Days(DateOnly from, int count, Func<int, double> of) =>
        [.. Enumerable.Range(0, count).Select(i => new SeriesPoint(from.AddDays(i), (decimal)of(i)))];

    /// <summary>Börsenwert 30.000, Wirtschaftsleistung 20.000, Gewinne 1.500 Milliarden US-Dollar, Preise und Kurse unverändert.</summary>
    private static Dictionary<string, IReadOnlyList<SeriesPoint>> Usa() => new()
    {
        [RiskIds.Shares] = Months(_ => 100, Count - 1), [RiskIds.Equities] = Months(_ => 30_000_000, Count - 3, 3), [RiskIds.Output] = Months(_ => 20_000, Count - 3, 3), [FactorIds.Profits] = Months(_ => 1500, Count - 3, 3),
        [RiskIds.Prices] = Months(_ => 100, Count - 1), [RiskIds.Yield10] = Months(_ => 4), [RiskIds.Bill] = Months(_ => 5), [RiskIds.Corporate] = Months(_ => 6), [RiskIds.Sahm] = Months(_ => 0.1, Count - 1),
        [MarketIds.Vix] = Days(new(2000, 1, 1), 9800, i => 20 + 5 * Math.Sin(i / 40d)),
    };

    private static double Now(IEnumerable<Factor> factors, string id) => factors.Single(f => f.Id == id).Points[^1].Value;

    [Fact]
    public void Bewertung_der_USA_rechnet_in_den_ueblichen_Groessen()
    {
        var factors = FactorMath.OfStocks(Usa(), null, Today);
        Now(factors, Factor.Buffett).Should().BeApproximately(150, 1e-9, "30.000 von 20.000 sind 150 Prozent");
        Now(factors, Factor.Cape).Should().BeApproximately(20, 1e-9);
        Now(factors, Factor.Premium).Should().BeApproximately(1, 1e-9, "5 % Gewinnrendite gegen 4 % Zins ohne Inflation");
        Now(factors, Factor.Curve).Should().Be(-1);
        Now(factors, Factor.Spread).Should().Be(2);
        factors.Single(f => f.Id == Factor.Mood).Points.Should().BeEmpty("ohne Kurse der US-Aktien gibt es keine Stimmung");
    }

    [Fact]
    public void Der_Boersenwert_folgt_bis_zur_naechsten_Bilanz_dem_Kurs()
    {
        var usa = Usa();
        // Letzte bekannte Bilanz: drittes Quartal 2026, Stand Ende September. Danach steigen die Kurse um ein Fünftel.
        usa[RiskIds.Shares] = Months(i => First.AddMonths(i) > new DateOnly(2026, 9, 1) ? 120 : 100, Count - 1);
        usa[MarketIds.LargeCapEtf] = [new(new(2026, 11, 3), 600), new(new(2026, 12, 3), 660)];
        Now(FactorMath.OfStocks(usa, null, Today), Factor.Buffett).Should().BeApproximately(150 * 1.2 * 1.1, 1e-6, "im Dezember setzt der Fonds den Index fort");
    }

    [Fact]
    public void Nichts_schaut_in_die_Zukunft()
    {
        var usa = Usa();
        foreach (var id in new[] { RiskIds.Shares, RiskIds.Equities, RiskIds.Output, FactorIds.Profits, RiskIds.Prices, RiskIds.Yield10 })
            usa[id] = [.. usa[id].Select((p, i) => p with { Value = p.Value * (decimal)(1 + 0.3 * Math.Sin(i / 9d) + i / 300d) })];
        var shares = TrendIndicators.Calculate(Days(new(2000, 1, 1), 9800, i => 100 + 20 * Math.Sin(i / 70d) + i / 50d), false)!;
        var full = FactorMath.OfStocks(usa, shares, Today);
        var then = new DateOnly(2019, 8, 31);
        var cut = usa.ToDictionary(s => s.Key, s => (IReadOnlyList<SeriesPoint>)[.. s.Value.Where(p => p.Day <= then)]);
        var early = FactorMath.OfStocks(cut, TrendIndicators.Calculate(Days(new(2000, 1, 1), then.DayNumber - new DateOnly(2000, 1, 1).DayNumber + 1, i => 100 + 20 * Math.Sin(i / 70d) + i / 50d), false), then);
        foreach (var factor in early)
            factor.Points[^1].Value.Should().BeApproximately(full.Single(f => f.Id == factor.Id).Points.Last(p => p.Day <= then).Value, 1e-9, factor.Id);
    }

    [Fact]
    public void Stimmung_ist_Angst_wenn_alles_zugleich_kippt()
    {
        var usa = Usa();
        usa[RiskIds.Corporate] = Months(i => i == Count - 1 ? 9 : 6 + 0.1 * Math.Sin(i));
        usa[MarketIds.Vix] = Days(new(2000, 1, 1), 9859, i => i > 9850 ? 60 : 20 + 5 * Math.Sin(i / 40d));
        var shares = TrendIndicators.Calculate(Days(new(2000, 1, 1), 9859, i => i > 9850 ? 60 : 100 + Math.Sin(i / 30d)), false)!;
        var mood = FactorMath.OfStocks(usa, shares, Today).Single(f => f.Id == Factor.Mood).Points;
        mood.Should().OnlyContain(p => p.Value >= 0 && p.Value <= 100);
        // Der Kreditaufschlag vom Dezember gilt erst am Monatsende, bis dahin zählt der vom November.
        mood[^1].Value.Should().BeLessThan(35);
        mood[^100].Value.Should().BeGreaterThan(mood[^1].Value);
    }

    [Fact]
    public void Ausschuettungen_ergeben_sich_aus_beiden_Reihen_und_ein_verrutschter_Termin_stoert_nicht()
    {
        // Jedes Jahr 3 %, im letzten zehn Tage früher: Kurz lägen zwei Ausschüttungen im selben Jahr.
        int[] paid = [100, 465, 830, 1195, 1560, 1925, 2280];
        var total = Days(new(2015, 1, 1), 2300, i => Math.Pow(1.03, paid.Count(p => p <= i)) * 100);
        var factors = FactorMath.OfFund(total, Days(new(2015, 1, 1), 2300, _ => 100));
        Now(factors, Factor.Dividend).Should().BeApproximately(3, 1e-3);
        factors.Single(f => f.Id == Factor.Dividend).Points.Skip(200).Should().OnlyContain(p => p.Value < 3.01);
        FactorMath.OfFund(total, []).Should().BeEmpty();
    }

    [Fact]
    public void Rohstoffe_messen_am_eigenen_Zehnjahresschnitt_nach_Abzug_der_Inflation()
    {
        var series = new Dictionary<string, IReadOnlyList<SeriesPoint>>
        {
            [RiskIds.Prices] = Months(_ => 100, Count - 1), [FactorIds.WorldBank("silver")] = Months(i => i == Count - 2 ? 5 : 10, Count - 1), [FactorIds.WorldBank("gold")] = Months(_ => 800, Count - 1),
            [FactorIds.Positions("silver")] = [.. Enumerable.Range(0, 400).Select(i => new SeriesPoint(new DateOnly(2019, 4, 30).AddDays(7 * i), i == 399 ? 30 : i % 20))],
        };
        var silver = FactorMath.OfGood("silver", series, Today);
        Now(silver, Factor.RealPrice).Should().BeApproximately((5 / (10 - 5 / 120d) - 1) * 100, 1e-6);
        Now(silver, Factor.GoldSilver).Should().Be(160);
        Now(silver, Factor.PositionIndex).Should().Be(100, "so viele Käufe gab es drei Jahre lang nicht");
        silver.Single(f => f.Id == Factor.Positions).Points[0].Day.Should().Be(new DateOnly(2019, 5, 4), "der Bericht vom Dienstag erscheint am Freitagabend");
        silver.Single(f => f.Id == Factor.PositionIndex).Points[0].Day.Should().BeAfter(new(2022, 3, 1));
        FactorMath.OfGood("copper", series, Today).Should().BeEmpty();
    }

    [Fact]
    public void Ein_Monatsmarkt_kennt_den_Wert_vom_Monatsende_ein_Tagesmarkt_erst_ab_dem_Tag()
    {
        var factor = new Factor("x", [new(new(2020, 1, 31), 1), new(new(2020, 2, 29), 2)], 40);
        TrendLines Lines(int perWeek, params DateOnly[] days) => new(days, [.. days.Select(_ => 1d)], perWeek, new Dictionary<string, double?[]>());
        FactorMath.Beside(Lines(0, new(2020, 1, 1), new(2020, 2, 1), new(2020, 3, 1), new(2020, 5, 1)), [factor])["x"].Should().Equal(1, 2, 2, null);
        FactorMath.Beside(Lines(5, new(2020, 1, 30), new(2020, 1, 31), new(2020, 2, 28), new(2020, 5, 1)), [factor])["x"].Should().Equal(null, 1, 1, null);
    }

    [Fact]
    public void Signale_gelten_nur_fuer_ihre_Werte()
    {
        Factor[] factors = [new(Factor.RealYieldChange, [new(Today, -1)], 100, true), new(Factor.RealPrice, [new(Today, -25)], 100)];
        FactorSignals.Active(FactorSignals.Goods, "gold", factors, Today).Should().Equal("real-low", "real-deep", "real-yield-falling");
        FactorSignals.Active(FactorSignals.Goods, "corn", factors, Today).Should().Equal("real-low", "real-deep");
        FactorSignals.Active(FactorSignals.Goods, "corn", factors, Today.AddDays(200)).Should().BeEmpty("veraltete Werte sagen nichts über heute");
        FactorSignals.Stocks.Concat(FactorSignals.Goods).Select(s => s.Signal.Id).Should().OnlyHaveUniqueItems();
        FactorSignals.Records(FactorSignals.Goods, []).Should().HaveCount(FactorSignals.Goods.Count).And.OnlyContain(r => r.Verdict == SignalVerdict.Thin);
    }

    [Fact]
    public void Ein_einzelner_Wert_kann_der_Regel_widersprechen()
    {
        // Der Preis steigt stetig: Nach „teuer“ ging es hier trotzdem weiter nach oben, und zwar schneller als sonst.
        DateOnly[] days = [.. Enumerable.Range(0, 600).Select(i => new DateOnly(1970, 1, 1).AddMonths(i))];
        double[] closes = [.. days.Select((d, i) => Math.Exp(i / 100d + (i % 60 >= 30 ? 0.02 * (i % 60 - 30) : 0.6 * (60 - i % 60 - 30) / 30)))];
        var lines = new TrendLines(days, closes, 0, new Dictionary<string, double?[]> { [Factor.RealPrice] = [.. days.Select((d, i) => (double?)(i % 60 is >= 28 and < 40 ? 60 : 10))] });
        var own = FactorSignals.Own(FactorSignals.Goods, "gold", lines);
        own.Single(o => o.Id == "real-high").First.Should().BePositive();
        own.Single(o => o.Id == "real-high").Second.Should().BePositive();
        own.Single(o => o.Id == "real-deep").Should().Be(new OwnRecord("real-deep", null, null));
        FactorSignals.Records(FactorSignals.Goods, [("gold", lines with { Values = new Dictionary<string, double?[]> { [Factor.RealPrice] = [.. lines.Values[Factor.RealPrice].Select((v, i) => i < 120 ? null : v)] } })])
            .Single(r => r.Id == "real-high").Halves.Select(h => h.From).Should().Equal(1980, 1998);
        FactorSignals.Own(FactorSignals.Goods, "corn", lines).Should().NotContain(o => o.Id == "real-yield-falling");
    }

    [Fact]
    public void Spaetere_Jahre_zeigen_was_nach_guenstig_und_teuer_kam()
    {
        // Zwanzig Jahre im Wechsel: fünf günstig mit Anstieg, fünf teuer mit Rückgang.
        double?[] price = [.. Enumerable.Range(0, 480).Select(i => (double?)(100 * Math.Exp(0.5 * -Math.Cos(i * 2 * Math.PI / 120))))];
        int?[] zones = [.. price.Select(p => (int?)(p < 80 ? 0 : p > 120 ? 2 : 1))];
        var later = LaterYears.Calculate("x", 5, 1980, 2000, [new(zones, price)], 0)!;
        later.Now.Should().Be("low");
        later.Halves.Select(h => (h.From, h.To, h.Cases)).Should().Equal((1980, 1999, 4), (2000, 2014, 3));
        later.Halves.Should().OnlyContain(h => h.Groups[0].Yearly > 5 && h.Groups[2].Yearly < -5);
        LaterYears.Calculate("x", 5, 1980, 2030, [new(zones, price)], 0).Should().BeNull("der zweite Zeitraum ist leer");
    }

    [Fact]
    public void Saison_zaehlt_Monate_die_in_beiden_Zeitraeumen_ueber_oder_unter_dem_Durchschnitt_lagen()
    {
        IReadOnlyList<MonthReturn> Market(double winter) =>
            [.. Enumerable.Range(0, 240).Select(i => new MonthReturn(2000 + i / 12, i % 12 + 1, i % 12 == 6 ? i < 120 ? 0.05 : -0.05 : i % 12 + 1 is >= 11 or <= 4 ? winter : i < 120 ? 0.01 : -0.01, false)), new(2020, 1, 9, true)];
        var season = Seasonality.Calculate(Market(0.02), 2010)!;
        (season.From, season.To, season.Steady).Should().Be((2000, 2019, 11), "nur der Juli lag erst über, dann unter dem Durchschnitt");
        season.Months[0].Should().Be(new SeasonMonth(1, 2, 2), "der laufende Monat zählt nicht");
        Seasonality.Calculate(Market(0.02), 2017).Should().BeNull("drei Jahre sind zu wenig");

        var record = Seasonality.Winter([Market(0.03), Market(0.03), Market(0.03)], 2010)!;
        record.Verdict.Should().Be(SignalVerdict.Helped);
        record.Halves.Should().OnlyContain(h => h.Markets == 3 && h.Better == 3 && h.Gain > 5);
        Seasonality.Winter([Market(0.03)], 2010).Should().BeNull();
    }
}
