using System.Globalization;
using KryptoSteuer.Application.Assets;

namespace KryptoSteuer.Importers.Tests.Assets;

public class TradingHoursTests
{
    [Theory]
    [InlineData("2026-01-01")] // Neujahr
    [InlineData("2026-01-19")] // Martin Luther King Jr. Day
    [InlineData("2026-02-16")] // Presidents' Day
    [InlineData("2026-04-03")] // Karfreitag
    [InlineData("2026-05-25")] // Memorial Day
    [InlineData("2026-06-19")] // Juneteenth
    [InlineData("2026-07-03")] // 4. Juli fällt auf einen Samstag
    [InlineData("2026-09-07")] // Labor Day
    [InlineData("2026-11-26")] // Thanksgiving
    [InlineData("2026-12-25")]
    [InlineData("2027-03-26")] // Karfreitag
    [InlineData("2027-06-18")] // Samstag, vorgezogen
    [InlineData("2027-07-05")] // Sonntag, nachgeholt
    [InlineData("2027-12-24")] // Weihnachten am Samstag
    [InlineData("2026-12-26")] // Wochenende
    public void An_Feiertagen_und_Wochenenden_ist_die_US_Boerse_zu(string day) => TradingHours.IsDay(AssetClass.Stocks, Day(day)).Should().BeFalse();

    [Theory]
    [InlineData("2026-12-24")]
    [InlineData("2026-12-28")]
    [InlineData("2026-10-12")] // Columbus Day: nur Anleihen ruhen
    [InlineData("2027-12-31")] // Neujahr am Samstag wird nicht vorgezogen
    public void An_anderen_Tagen_ist_sie_offen(string day) => TradingHours.IsDay(AssetClass.Stocks, Day(day)).Should().BeTrue();

    [Fact]
    public void Rohstoffe_ruhen_nur_an_drei_Feiertagen()
    {
        var closed = Enumerable.Range(0, 365).Select(new DateOnly(2026, 1, 1).AddDays).Where(d => d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !TradingHours.IsDay(AssetClass.Commodities, d));
        closed.Should().Equal(new DateOnly(2026, 1, 1), new DateOnly(2026, 4, 3), new DateOnly(2026, 12, 25));
    }

    [Theory]
    [InlineData("2026-12-28T14:30Z", true)] // 9.30 Uhr in New York
    [InlineData("2026-12-28T21:00Z", false)] // Schluss um 16 Uhr
    [InlineData("2026-12-24T17:59Z", true)]
    [InlineData("2026-12-24T18:00Z", false)] // Heiligabend endet um 13 Uhr
    [InlineData("2026-11-27T18:30Z", false)] // Tag nach Thanksgiving
    [InlineData("2026-12-25T16:00Z", false)]
    public void Aktien_haben_kurze_Tage(string at, bool open) => TradingHours.IsOpen(AssetClass.Stocks, At(at)).Should().Be(open);

    [Theory]
    [InlineData("2026-12-27T23:00Z", true)] // Sonntag 18 Uhr beginnt der Montag
    [InlineData("2026-12-28T22:30Z", false)] // tägliche Pause von 17 bis 18 Uhr
    [InlineData("2026-12-24T23:30Z", false)] // gehört schon zum Feiertag
    [InlineData("2026-12-25T23:30Z", false)] // danach kommt das Wochenende
    public void Rohstoffe_handeln_fast_rund_um_die_Uhr(string at, bool open) => TradingHours.IsOpen(AssetClass.Commodities, At(at)).Should().Be(open);

    private static DateOnly Day(string day) => DateOnly.Parse(day, CultureInfo.InvariantCulture);
    private static DateTimeOffset At(string at) => DateTimeOffset.Parse(at, CultureInfo.InvariantCulture);
}
