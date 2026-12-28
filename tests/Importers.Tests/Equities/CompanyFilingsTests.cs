using System.Globalization;
using System.Text;
using System.Text.Json;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Equities;

namespace KryptoSteuer.Importers.Tests.Equities;

public sealed class CompanyFilingsTests
{
    private static DateOnly D(string day) => DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static CompanyFiling F(string form, string day, string items = "", string document = "a.htm") => new($"{form}-{day}", form, D(day), items, document);

    [Fact]
    public void Liest_die_Spalten_der_Liste_aelteste_zuerst()
    {
        using var doc = JsonDocument.Parse("""{"cik":"77","filings":{"recent":{"accessionNumber":["0001-26-2","0001-26-1"],"filingDate":["2026-05-01","2026-04-30"],"form":["10-Q","8-K"],"items":["","2.02,9.01"],"primaryDocument":["q.htm","e.htm"]},"files":[]}}""");
        CompanyFilings.Read(doc.RootElement).Should().Equal(new CompanyFiling("0001-26-1", "8-K", D("2026-04-30"), "2.02,9.01", "e.htm"), new CompanyFiling("0001-26-2", "10-Q", D("2026-05-01"), "", "q.htm"));
    }

    [Fact]
    public void Zu_jedem_Bericht_zaehlt_die_letzte_Meldung_davor_Zwischenstaende_nicht()
    {
        CompanyFiling[] filings =
        [
            F("8-K", "2026-01-08", "2.02"), F("8-K", "2026-01-28", "2.02,9.01"), F("10-K", "2026-01-30"), F("8-K", "2026-03-10", "5.02"),
            F("8-K", "2026-04-29", "2.02"), F("10-Q", "2026-05-08"), F("8-K", "2026-07-29", "2.02,7.01"),
        ];
        CompanyFilings.ResultsOf(filings).Should().Equal(D("2026-01-28"), D("2026-04-29"), D("2026-07-29"));
        CompanyFilings.ResultsOf([F("6-K", "2026-04-22"), F("20-F", "2026-02-20")]).Should().BeEmpty("ausländische Firmen kennzeichnen Geschäftszahlen nicht");
    }

    private static readonly DateOnly[] Regular = [D("2025-01-29"), D("2025-04-30"), D("2025-07-30"), D("2025-10-29"), D("2026-01-28"), D("2026-04-29"), D("2026-07-29"), D("2026-10-28")];

    [Fact]
    public void Der_naechste_Termin_folgt_dem_Vorjahr_und_nennt_wie_gut_das_frueher_traf()
    {
        var d = CompanyFilings.DatesOf(Regular, [], D("2026-12-28"))!;
        (d.Last, d.Next, d.OffDays, d.Checked).Should().Be((D("2026-10-28"), D("2027-01-27"), 0, 4));

        DateOnly[] shifted = [.. Regular[..7], D("2026-11-02")];
        d = CompanyFilings.DatesOf(shifted, [], D("2026-12-28"))!;
        (d.OffDays, d.From, d.Until).Should().Be((5, D("2027-01-22"), D("2027-02-01")));
    }

    [Fact]
    public void Ohne_erkennbares_Muster_nennt_die_App_keinen_Termin()
    {
        CompanyFilings.DatesOf([], [], D("2026-12-28")).Should().BeNull();
        CompanyFilings.DatesOf(Regular[^3..], [], D("2026-12-28"))!.Next.Should().BeNull("ohne Vorjahr lässt sich nichts prüfen");
        CompanyFilings.DatesOf([.. Regular[..6], D("2026-08-25"), D("2026-10-28")], [], D("2026-12-28"))!.Next.Should().BeNull("26 Tage daneben ist kein Muster");
        CompanyFilings.DatesOf(Regular, [], D("2027-06-01"))!.Next.Should().Be(D("2027-07-28"), "ein verstrichener Termin wird nicht mehr angekündigt");
    }

    [Fact]
    public void Misst_die_Bewegung_vom_Schluss_davor_bis_zum_Schluss_danach()
    {
        var closes = Enumerable.Range(0, 200).Select(i => D("2026-06-01").AddDays(i)).Where(d => d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)).Select((d, i) => new SeriesPoint(d, d > D("2026-07-29") ? 110 + i % 2 : 100 + i % 2)).ToArray();
        var d = CompanyFilings.DatesOf(Regular, closes, D("2026-12-28"))!;

        d.Moves.Select(m => m.Day).Should().Equal(D("2026-10-28"), D("2026-07-29"));
        d.Moves[1].Percent.Should().BeInRange(8.5, 11.5);
        d.UsualMove.Should().BeLessThan(1.1);
        CompanyFilings.DatesOf(Regular, [], D("2026-12-28"))!.UsualMove.Should().BeNull();
    }

    private static string Form(string transactions, string planned = "0", int issuer = 77, string relation = "<isOfficer>1</isOfficer><officerTitle>Chief Executive Officer</officerTitle>") =>
        $"<?xml version=\"1.0\"?><ownershipDocument><issuer><issuerCik>{issuer:D10}</issuerCik></issuer><reportingOwner><reportingOwnerId><rptOwnerCik>0000000009</rptOwnerCik><rptOwnerName>Muster Erika</rptOwnerName></reportingOwnerId><reportingOwnerRelationship>{relation}</reportingOwnerRelationship></reportingOwner><aff10b5One>{planned}</aff10b5One><nonDerivativeTable>{transactions}</nonDerivativeTable></ownershipDocument>";

    private static string Trade(string code, string day, string shares, string? price) =>
        $"<nonDerivativeTransaction><transactionDate><value>{day}</value></transactionDate><transactionCoding><transactionCode>{code}</transactionCode></transactionCoding><transactionAmounts><transactionShares><value>{shares}</value></transactionShares><transactionPricePerShare>{(price is null ? "<footnoteId id=\"F1\"/>" : $"<value>{price}</value>")}</transactionPricePerShare></transactionAmounts></nonDerivativeTransaction>";

    private static IReadOnlyList<InsiderTrade> Read(string xml) => CompanyFilings.ReadForm(new MemoryStream(Encoding.UTF8.GetBytes(xml)), 77);

    [Fact]
    public void Liest_nur_Kaeufe_und_Verkaeufe_am_Markt_und_merkt_sich_keinen_Namen()
    {
        var trades = Read(Form(Trade("P", "2026-12-01", "1000", "50.5") + Trade("A", "2026-12-01", "9999", "0") + Trade("S", "2026-12-02-05:00", "10", null)));

        trades.Should().Equal(new InsiderTrade(D("2026-12-01"), "0000000009", "Chief Executive Officer", true, false, 50500), new InsiderTrade(D("2026-12-02"), "0000000009", "Chief Executive Officer", false, false, null));
        JsonSerializer.Serialize(trades).Should().NotContain("Erika");
        Read(Form(Trade("P", "2026-12-01", "1", "1"), issuer: 78)).Should().BeEmpty("die Meldung betrifft eine andere Firma");
        Read(Form(Trade("P", "2026-12-01", "1", "1"), relation: "<isDirector>true</isDirector>")).Single().Role.Should().Be("Director");
    }

    [Fact]
    public void Geplante_Kaeufe_zaehlen_nicht_und_fehlende_Preise_werden_genannt()
    {
        InsiderTrade T(string day, string person, bool buy, bool planned, decimal? usd) => new(D(day), person, "Director", buy, planned, usd);
        var events = new CompanyEvents([], new Dictionary<string, IReadOnlyList<InsiderTrade>>
        {
            ["a"] = [T("2026-12-01", "1", true, false, 100), T("2026-12-02", "1", true, false, 200)], ["b"] = [T("2026-11-01", "2", true, false, null)],
            ["c"] = [T("2026-11-01", "3", true, true, 999)], ["d"] = [T("2026-10-01", "4", false, true, 70), T("2026-10-01", "4", false, false, 30)], ["e"] = [T("2026-01-01", "5", true, false, 555)],
        }, 3);
        var s = CompanyFilings.InsiderOf(events, D("2026-12-28"));

        (s.Buyers, s.BoughtUsd, s.Sellers, s.SoldUsd, s.PlannedSoldUsd, s.Unpriced, s.Skipped).Should().Be((2, 300m, 1, 100m, 70m, 1, 3));
        s.Buys.Select(b => b.Day).Should().BeInDescendingOrder().And.HaveCount(3);
    }
}
