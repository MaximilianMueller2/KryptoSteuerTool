using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Importers.Tests.Market;

public class MarketCalendarTests
{
    private static readonly DateTime Today = new(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc);

    private static EventKind Kind(string id, DateTime? now = null) => MarketCalendar.Upcoming(now ?? Today).Kinds.Single(k => k.Id == id);

    [Fact]
    public void Nennt_je_Art_die_naechsten_Termine_der_Reihe_nach()
    {
        var calendar = MarketCalendar.Upcoming(Today);

        calendar.Kinds.Select(k => k.Next[0].Day).Should().BeInAscendingOrder();
        calendar.Kinds.Should().OnlyContain(k => k.Next.Count > 0 && k.Next.Count <= 4 && k.Url.StartsWith("https://"));
        calendar.Ended.Should().BeEmpty();
        Kind("fed").Next.Select(e => e.Day).Should().Equal(new DateOnly(2027, 1, 27), new DateOnly(2027, 3, 17), new DateOnly(2027, 4, 28), new DateOnly(2027, 6, 9));
    }

    [Theory]
    [InlineData("jobs", 2027, 1, 8, 13, 30)]
    [InlineData("inflation", 2027, 1, 13, 13, 30)]
    [InlineData("fed", 2027, 1, 27, 19, 0)]
    [InlineData("ecb", 2027, 2, 4, 13, 15)]
    [InlineData("harvest", 2027, 1, 12, 17, 0)]
    public void Rechnet_die_Ortszeit_in_UTC_um(string id, int year, int month, int day, int hour, int minute) =>
        Kind(id).Next[0].AtUtc.Should().Be(new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Utc));

    [Fact]
    public void Kennt_die_Wochen_in_denen_die_USA_schon_Sommerzeit_haben() =>
        Kind("fed", new(2027, 3, 1, 0, 0, 0, DateTimeKind.Utc)).Next[0].AtUtc.Should().Be(new DateTime(2027, 3, 17, 18, 0, 0, DateTimeKind.Utc));

    [Fact]
    public void Die_Strategiesitzung_der_Fed_im_Oktober_bringt_keinen_Zinsentscheid() =>
        Kind("fed", new(2027, 10, 1, 0, 0, 0, DateTimeKind.Utc)).Next.Select(e => e.Day).Should().Equal(new DateOnly(2027, 11, 17), new DateOnly(2028, 1, 26));

    [Fact]
    public void Lagerberichte_kommen_jede_Woche_und_in_Feiertagswochen_an_einem_anderen_Tag()
    {
        var january = new DateTime(2027, 1, 14, 0, 0, 0, DateTimeKind.Utc);

        Kind("oilstock", january).Next.Take(2).Should().Equal(new CalendarDate(new(2027, 1, 21), new DateTime(2027, 1, 21, 17, 0, 0, DateTimeKind.Utc)), new CalendarDate(new(2027, 1, 27), new DateTime(2027, 1, 27, 15, 30, 0, DateTimeKind.Utc)));
        Kind("gasstock", new(2027, 11, 8, 0, 0, 0, DateTimeKind.Utc)).Next.Take(3).Select(e => e.Day).Should().Equal(new DateOnly(2027, 11, 10), new DateOnly(2027, 11, 18), new DateOnly(2027, 11, 24));
    }

    [Fact]
    public void Am_Tag_selbst_steht_der_Termin_noch_da_am_Tag_danach_nicht_mehr()
    {
        Kind("jobs", new(2027, 1, 8, 20, 0, 0, DateTimeKind.Utc)).Next[0].Day.Should().Be(new DateOnly(2027, 1, 8));
        // 23:30 UTC ist in Deutschland schon der nächste Tag.
        Kind("jobs", new(2027, 1, 8, 23, 30, 0, DateTimeKind.Utc)).Next[0].Day.Should().Be(new DateOnly(2027, 2, 5));
    }

    [Fact]
    public void Sagt_es_wenn_die_Liste_zu_Ende_ist()
    {
        var calendar = MarketCalendar.Upcoming(new(2027, 6, 7, 12, 0, 0, DateTimeKind.Utc));
        calendar.Kinds.Should().NotContain(k => k.Id == "opec");
        calendar.Ended.Select(k => k.Name).Should().Equal("Treffen der OPEC+");

        MarketCalendar.Upcoming(new(2028, 6, 1, 0, 0, 0, DateTimeKind.Utc)).Kinds.Should().BeEmpty();
    }

    [Fact]
    public void Eingetippte_Termine_liegen_auf_den_ueblichen_Wochentagen()
    {
        IEnumerable<DayOfWeek> Days(string id) => MarketCalendar.All(id).Select(d => d.Day.DayOfWeek).Distinct();

        Days("fed").Should().Equal(DayOfWeek.Wednesday);
        Days("ecb").Should().Equal(DayOfWeek.Thursday);
        Days("jobs").Should().Equal(DayOfWeek.Friday);
        Days("inflation").Concat(Days("harvest")).Should().NotContain([DayOfWeek.Saturday, DayOfWeek.Sunday]);
        MarketCalendar.All("inflation").Should().HaveCount(12);
        MarketCalendar.All("jobs").Should().HaveCount(12);
        MarketCalendar.All("harvest").Should().HaveCount(12);
        MarketCalendar.All("ecb").Should().HaveCount(8);
    }

    [Fact]
    public void Jeder_Wert_bekommt_nur_Termine_die_ihn_betreffen()
    {
        string[] Of(string asset) => [.. MarketCalendar.Upcoming(Today).Kinds.Where(k => k.Assets.Contains(asset)).Select(k => k.Id).Order(StringComparer.Ordinal)];

        Of("us").Should().Equal("fed", "inflation", "jobs");
        Of("germany").Should().Equal("ecb", "fed", "inflation", "jobs");
        Of("oil").Should().Equal("fed", "oilstock", "opec");
        Of("gas").Should().Equal("gasstock");
        Of("wheat").Should().Equal("harvest");
        Of("gold").Should().Equal("fed", "inflation", "jobs");
        Of("coffee").Should().BeEmpty();
    }

    [Fact]
    public void Jede_Art_gehoert_zu_mindestens_einem_bekannten_Wert() =>
        MarketCalendar.Upcoming(Today).Kinds.Should().OnlyContain(k => k.Assets.Count > 0 && k.Assets.All(a => AssetCatalog.Find(a) != null));
}
