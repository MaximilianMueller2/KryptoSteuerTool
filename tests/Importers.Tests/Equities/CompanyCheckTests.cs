using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Equities;

namespace KryptoSteuer.Importers.Tests.Equities;

public sealed class CompanyCheckTests
{
    private static readonly DateOnly Day = new(2026, 12, 24);

    private static CompanyPeriod Year(int year, decimal revenue, decimal net) => new(new(year, 12, 31), 0)
    {
        Revenue = revenue, NetIncome = net, OperatingIncome = net * 1.25m, GrossProfit = revenue * 0.5m, OperatingCash = net * 1.2m, Capex = net * 0.2m, Assets = revenue * 2, Equity = revenue,
        Debt = net * 2, Cash = net, Interest = net / 20, CurrentAssets = revenue / 2, CurrentLiabilities = revenue / 4, DilutedShares = 100,
    };

    /// <summary>Umsatz und Gewinn wachsen zehn Prozent im Jahr, 20 % Nettomarge.</summary>
    private static CompanyNumbers Numbers(Func<CompanyPeriod, CompanyPeriod>? change = null)
    {
        var years = Enumerable.Range(0, 6).Select(i => (decimal)Math.Pow(1.1, i) * 1000).Select((r, i) => (change ?? (y => y))(Year(2020 + i, r, r * 0.2m))).ToArray();
        return new("Muster", "USD", 100, years, years[^1]);
    }

    private static CompanyCheck Check(CompanyNumbers? numbers, decimal? price = 40, string sector = "Technologie", IReadOnlyList<SeriesPoint>? closes = null) => CompanyChecks.Of(new(numbers, price, 1, sector, closes ?? []));
    private static CheckQuestion Q(CompanyCheck c, CheckId id) => c.Questions.Single(q => q.Id == id);

    [Fact]
    public void Fuenf_Fragen_mit_Skala_und_Belegen()
    {
        var c = Check(Numbers());

        c.Questions.Select(q => q.Id).Should().Equal(CheckId.Growth, CheckId.Profit, CheckId.Price, CheckId.Solid, CheckId.Calm);
        Q(c, CheckId.Growth).Readings.Single(r => r.Id == "revenueGrowth").Value.Should().BeApproximately(10, 0.01);
        Q(c, CheckId.Growth).Position.Should().BeInRange(55, 75);
        Q(c, CheckId.Profit).Readings.Single(r => r.Id == "operatingMargin").Value.Should().BeApproximately(25, 0.01);
        // Marktwert 4.000, Gewinn 322,1.
        Q(c, CheckId.Price).Readings.Single(r => r.Id == "pe").Value.Should().BeApproximately(12.4, 0.05);
        Q(c, CheckId.Solid).Position.Should().BeGreaterThan(60);
        c.MarketCapUsd.Should().Be(4000);
    }

    [Fact]
    public void Ohne_Zahlen_fehlt_alles_ausser_der_Schwankung()
    {
        var closes = Enumerable.Range(0, 200).Select(i => new SeriesPoint(Day.AddDays(i - 200), i % 2 == 0 ? 100 : 102)).ToArray();
        var c = Check(null, closes: closes);

        c.Questions.Where(q => q.Position is null).Select(q => (q.Id, q.Missing)).Should().Equal((CheckId.Growth, CheckGap.NoNumbers), (CheckId.Profit, CheckGap.NoNumbers), (CheckId.Price, CheckGap.NoNumbers), (CheckId.Solid, CheckGap.NoNumbers));
        Q(c, CheckId.Calm).Readings.Single(r => r.Id == "volatility").Value.Should().BeApproximately(31.4, 1);
    }

    [Fact]
    public void Verlust_ergibt_kein_KGV_sondern_einen_Grund()
    {
        var price = Q(Check(Numbers(y => y with { NetIncome = -50, OperatingIncome = -40, OperatingCash = -30 })), CheckId.Price);

        (price.Position, price.Missing).Should().Be((null, CheckGap.Loss));
        price.Readings.Select(r => r.Id).Should().Contain("ps").And.NotContain("pe");
    }

    [Fact]
    public void Bei_Banken_gelten_Schulden_nicht_als_Warnung()
    {
        var c = Check(Numbers(), sector: "Banken und Versicherer");

        Q(c, CheckId.Solid).Missing.Should().Be(CheckGap.Bank);
        Q(c, CheckId.Profit).Readings.Select(r => r.Id).Should().Contain("roe").And.NotContain("fcfMargin");
        c.Implied.Should().BeNull();
    }

    [Fact]
    public void Passt_die_Aktienzahl_nicht_zum_Kurs_gibt_es_keine_Bewertung() =>
        Q(Check(Numbers() with { Shares = 1 }), CheckId.Price).Missing.Should().Be(CheckGap.Shares);

    [Fact]
    public void Was_der_Kurs_verlangt_wird_rueckwaerts_gerechnet()
    {
        var implied = Check(Numbers()).Implied!;
        // Freier Geldzufluss 322,1: Bei diesem Wachstum ergibt der Barwert den Marktwert.
        CompanyChecks.Worth(322.1, implied.GrowthPercent / 100).Should().BeApproximately(4000, 20);
        Check(Numbers(), 400).Implied!.GrowthPercent.Should().BeGreaterThan(implied.GrowthPercent + 20);
    }

    [Fact]
    public void Warnungen_nennen_Gewinn_ohne_Geld_Verwaesserung_und_negatives_Eigenkapital()
    {
        Check(Numbers()).Warnings.Should().BeEmpty();
        var years = Numbers(y => y with { OperatingCash = y.NetIncome * 0.5m, Equity = -5, DilutedShares = 100 + (y.End.Year - 2020) * 10 });

        Check(years).Warnings.Should().BeEquivalentTo([CheckWarning.Accruals, CheckWarning.NegativeEquity, CheckWarning.Dilution]);
    }

    [Fact]
    public void Ein_Aktiensplit_ist_keine_Verwaesserung() =>
        Check(Numbers(y => y with { DilutedShares = y.End.Year < 2025 ? 100 : 1000 })).Warnings.Should().BeEmpty();

    [Fact]
    public void Ein_Split_nach_dem_Bericht_ist_kein_Kurssturz_macht_aber_die_Bewertung_unsicher()
    {
        SeriesPoint[] Closes(DateOnly from) => [.. Enumerable.Range(0, 150).Select(i => new SeriesPoint(from.AddDays(i), (i % 2 == 0 ? 100m : 101m) / (i < 75 ? 1 : 10)))];
        var after = Check(Numbers(), closes: Closes(new(2026, 6, 1)));

        Q(after, CheckId.Calm).Readings.Single(r => r.Id == "worstFall").Value.Should().BeGreaterThan(-3);
        Q(after, CheckId.Calm).Readings.Single(r => r.Id == "volatility").Value.Should().BeLessThan(25);
        Q(after, CheckId.Price).Missing.Should().Be(CheckGap.Shares);
        Q(Check(Numbers(), closes: Closes(new(2025, 6, 1))), CheckId.Price).Missing.Should().BeNull("der Bericht kennt den Split schon");
    }

    [Fact]
    public void Wenige_Kurse_reichen_nicht() =>
        Q(Check(Numbers(), closes: [new(Day.AddDays(-1), 100), new(Day, 90)]), CheckId.Calm).Missing.Should().Be(CheckGap.NoPrices);

    [Theory]
    [InlineData(-10, 0)]
    [InlineData(0, 0)]
    [InlineData(5, 25)]
    [InlineData(10, 50)]
    [InlineData(99, 100)]
    public void Skalen_verlaufen_zwischen_den_Stuetzstellen(double value, double expected) => CompanyChecks.Along(value, (0, 0), (10, 50), (20, 100)).Should().Be(expected);
}
