using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Finance;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Importers.Tests.Finance;

/// <summary>Lange Geschichte weltweiter Aktien; alle Reihen sind erfunden.</summary>
public class LongRunTests
{
    private static readonly DateOnly Today = new(2026, 12, 29);

    /// <summary>Monatsenden von 2006 an, je Monat ein Faktor.</summary>
    private static List<SeriesPoint> Series(Func<int, decimal> factor, int from = 0, int months = 252)
    {
        var (result, level) = (new List<SeriesPoint>(), 100m);
        for (var i = 0; i < months; i++)
        {
            level *= factor(i);
            var month = new DateOnly(2006, 1, 1).AddMonths(i);
            // Zur Monatsmitte steht etwas anderes da; es zählt nur der letzte Tag.
            if (i >= from) result.AddRange([new(month.AddDays(14), 1m), new(month.AddMonths(1).AddDays(-1) is var last && last > Today ? Today : last, level)]);
        }

        return result;
    }

    [Fact]
    public void Anstieg_Schwankung_und_Preise_kommen_aus_vollen_Monaten()
    {
        var flat = Series(i => i % 2 == 0 ? 1.02m : 1.00m);
        var run = LongRun.Build(flat, flat, flat, Series(i => i % 2 == 0 ? 1.02m : 1.00m, 100), [new(new(2005, 5, 1), 50m), new(new(2010, 5, 1), 1m), new(new(2011, 5, 1), 3m)], Today)!;
        // Der Dezember 2026 läuft noch.
        (run.From, run.To, run.Months).Should().Be((new DateOnly(2006, 1, 1), new DateOnly(2026, 11, 1), 250));
        run.Growth.Should().BeApproximately(Math.Pow(1.02, 6) - 1, 0.001);
        run.Swing.Should().BeApproximately(Math.Log(1.02) / 2 * Math.Sqrt(12), 0.001);
        run.Inflation.Should().Be(2.0);
        run.Worst.Fall.Should().Be(0);
    }

    [Fact]
    public void Vor_dem_Weltfonds_zaehlen_die_Regionen_nach_Gewicht()
    {
        // Nur Japan steigt: 15 % davon kommen an.
        var run = LongRun.Build(Series(_ => 1m), Series(_ => 1m), Series(_ => 1.1m), Series(_ => 1m, 251), [], Today)!;
        run.Growth.Should().BeApproximately(Math.Pow(1.015, 12) - 1, 0.0001);
        run.Inflation.Should().BeNull();
    }

    [Fact]
    public void Groesster_Rueckschlag_mit_Tief_und_Erholung()
    {
        var s = Series(i => i is >= 24 and < 30 ? 0.9m : 1.01m);
        var worst = LongRun.Build(s, s, s, [], [], Today)!.Worst;
        (worst.Peak, worst.Low).Should().Be((new DateOnly(2007, 12, 1), new DateOnly(2008, 6, 1)));
        worst.Fall.Should().BeApproximately(1 - Math.Pow(0.9, 6), 0.0001);
        worst.Back.Should().Be(new DateOnly(2013, 10, 1));
        var end = Series(i => i >= 240 ? 0.9m : 1.01m);
        LongRun.Build(end, end, end, [], [], Today)!.Worst.Back.Should().BeNull();
    }

    [Fact]
    public void Unter_zwanzig_Jahren_oder_ohne_eine_Region_keine_Aussage()
    {
        var s = Series(_ => 1.01m);
        LongRun.Build(Series(_ => 1.01m, 60), s, s, [], [], Today).Should().BeNull();
        LongRun.Build([], s, s, [], [], Today).Should().BeNull();
    }

    [Fact]
    public void Angelegt_im_Monat_aus_Kaeufen_minus_Verkaeufen_der_letzten_zwoelf_Monate()
    {
        var (etf, eur, btc) = (new Asset { Symbol = "ETF", Name = "ETF", Class = AssetClass.Etf }, new Asset { Symbol = "EUR", Name = "Euro", Class = AssetClass.Fiat }, new Asset { Symbol = "BTC", Name = "Bitcoin", Class = AssetClass.Crypto });
        var assets = new[] { etf, eur, btc }.ToDictionary(a => a.Id);
        Transaction Trade(DateTimeOffset at, decimal amount, bool buy = true, Asset? what = null) => new()
        {
            Type = buy ? TransactionType.Buy : TransactionType.Sell, TimestampUtc = at, AccountId = Guid.NewGuid(), Source = "test", ExternalId = Guid.NewGuid().ToString(),
            Legs = [new() { AssetId = (what ?? etf).Id, Amount = 1m, Direction = buy ? LegDirection.In : LegDirection.Out }, new() { AssetId = eur.Id, Amount = amount, Direction = buy ? LegDirection.Out : LegDirection.In }],
        };
        DateTimeOffset Day(int year, int month) => new(year, month, 5, 12, 0, 0, TimeSpan.Zero);
        LongRun.InvestedPerMonth([Trade(Day(2024, 1), 900m), Trade(Day(2026, 2), 1_500m), Trade(Day(2026, 5), 300m, buy: false), Trade(Day(2026, 6), 5_000m, what: btc), Trade(Day(2026, 12), 700m)], assets, Today).Should().Be(100m);
        // Erst seit vier vollen Monaten dabei.
        LongRun.InvestedPerMonth([Trade(Day(2026, 8), 400m)], assets, Today).Should().Be(100m);
        LongRun.InvestedPerMonth([Trade(Day(2024, 1), 900m)], assets, Today).Should().BeNull();
        // Nur umgeschichtet.
        LongRun.InvestedPerMonth([Trade(Day(2026, 2), 904m), Trade(Day(2026, 5), 900m, buy: false)], assets, Today).Should().BeNull();
    }
}
