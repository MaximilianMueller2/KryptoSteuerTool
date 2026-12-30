using System.Diagnostics;
using KryptoSteuer.TaxEngine.Pricing;

namespace KryptoSteuer.TaxEngine.Tests;

/// <summary>Kursliste: letzter Kurs vor dem Zeitpunkt, höchstens fünf Tage alt, auch bei der vollen EZB-Historie schnell.</summary>
public sealed class PriceBookTests
{
    private static readonly Guid Usdt = Guid.NewGuid();
    private static DateTimeOffset Day(int day, int hour = 0) => new(2025, 1, day, hour, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Liefert_den_letzten_Kurs_vor_dem_Zeitpunkt_unabhaengig_von_der_Reihenfolge()
    {
        var book = new InMemoryPriceBook().Add(Usdt, Day(10), 3m, "c").Add(Usdt, Day(2), 1m, "a").Add(Usdt, Day(3), 2m, "b");

        book.Find(Usdt, Day(1)).Should().BeNull();
        book.Find(Usdt, Day(2))!.EurPrice.Should().Be(1m);
        book.Find(Usdt, Day(2, 23))!.EurPrice.Should().Be(1m);
        book.Find(Usdt, Day(8))!.EurPrice.Should().Be(2m, "fünf Tage alt ist gerade noch erlaubt");
        book.Find(Usdt, Day(8, 1)).Should().BeNull();
        book.Find(Usdt, Day(12))!.EurPrice.Should().Be(3m);
    }

    [Fact]
    public void Gleicher_Zeitpunkt_der_zuletzt_hinzugefuegte_Kurs_gilt_auch_nach_einer_Abfrage()
    {
        var book = new InMemoryPriceBook().Add(Usdt, Day(2), 1m, "a");
        book.Find(Usdt, Day(2))!.Source.Should().Be("a");
        book.Add(Usdt, Day(2), 2m, "b").Find(Usdt, Day(2))!.Source.Should().Be("b");
    }

    [Fact]
    public void Kurs_fuer_genau_eine_Buchung_gilt_nur_dort_und_verdeckt_keinen_anderen()
    {
        var book = new InMemoryPriceBook().Add(Usdt, Day(2), 1m, "minute").Add(Usdt, Day(2, 5), 9m, "nur hier", TimeSpan.Zero);

        book.Find(Usdt, Day(2, 5))!.EurPrice.Should().Be(9m);
        book.Find(Usdt, Day(2, 6))!.EurPrice.Should().Be(1m);
        new InMemoryPriceBook().Add(Usdt, Day(2), 9m, "nur hier", TimeSpan.Zero).Find(Usdt, Day(3)).Should().BeNull();
    }

    [Fact]
    public void Volle_EZB_Historie_laesst_sich_in_unter_zwei_Sekunden_laden_und_abfragen()
    {
        // Früher wurde nach jedem Kurs neu sortiert: bei 7.300 Kursen je Stablecoin dauerte das viele Sekunden, und zwar bei jeder Berechnung.
        var watch = Stopwatch.StartNew();
        var book = new InMemoryPriceBook();
        var start = new DateTimeOffset(1999, 1, 1, 0, 0, 0, TimeSpan.Zero);
        for (var i = 20_000; i >= 0; i--) book.Add(Usdt, start.AddDays(i / 2.0), 1m + i, "EZB");
        for (var i = 0; i < 20_000; i++) book.Find(Usdt, start.AddDays(i / 2.0))!.EurPrice.Should().Be(1m + i);
        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(2));
    }
}
