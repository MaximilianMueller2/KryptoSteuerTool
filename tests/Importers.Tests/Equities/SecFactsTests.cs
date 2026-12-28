using System.Globalization;
using System.Text.Json;
using KryptoSteuer.Application.Equities;

namespace KryptoSteuer.Importers.Tests.Equities;

public sealed class SecFactsTests
{
    private static DateOnly D(string day) => DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Baut eine Antwort wie <c>/api/xbrl/companyfacts/</c>. Zeilen: Kennzahl, Einheit, Beginn (leer bei Stichtagen), Ende, Wert, Formular, Meldetag.</summary>
    internal static string Facts(string taxonomy, params (string Concept, string Unit, string? Start, string End, decimal Value, string Form, string Filed)[] rows)
    {
        string Group(IEnumerable<(string Concept, string Unit, string? Start, string End, decimal Value, string Form, string Filed)> of) => string.Join(',', of.GroupBy(r => r.Concept).Select(c =>
            $"\"{c.Key}\":{{\"label\":\"x\",\"units\":{{{string.Join(',', c.GroupBy(r => r.Unit).Select(u => $"\"{u.Key}\":[{string.Join(',', u.Select(r => $"{{{(r.Start is null ? "" : $"\"start\":\"{r.Start}\",")}\"end\":\"{r.End}\",\"val\":{r.Value.ToString(CultureInfo.InvariantCulture)},\"form\":\"{r.Form}\",\"filed\":\"{r.Filed}\"}}"))}]"))}}}}}"));
        return $"{{\"cik\":1,\"entityName\":\"Muster Inc.\",\"facts\":{{\"dei\":{{{Group(rows.Where(r => r.Concept.StartsWith("Entity", StringComparison.Ordinal)))}}},\"{taxonomy}\":{{{Group(rows.Where(r => !r.Concept.StartsWith("Entity", StringComparison.Ordinal)))}}}}}}}";
    }

    private static CompanyNumbers Read(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return SecFacts.Read(doc.RootElement);
    }

    [Fact]
    public void Jahre_kommen_nur_aus_Jahresberichten_und_die_letzte_Meldung_gilt()
    {
        var n = Read(Facts("us-gaap",
            ("Revenues", "USD", "2024-01-01", "2024-12-31", 90, "10-K", "2025-02-01"), ("Revenues", "USD", "2024-01-01", "2024-12-31", 100, "10-K", "2026-02-01"),
            ("Revenues", "USD", "2025-01-01", "2025-12-31", 120, "10-K", "2026-02-01"), ("Revenues", "USD", "2024-07-01", "2025-06-30", 999, "10-Q", "2025-08-01"),
            ("NetIncomeLoss", "USD", "2025-01-01", "2025-12-31", 12, "10-K", "2026-02-01"), ("Assets", "USD", null, "2025-12-31", 300, "10-K", "2026-02-01")));

        n.Currency.Should().Be("USD");
        n.Years.Select(y => (y.End, y.Revenue, y.NetIncome, y.Assets)).Should().Equal((D("2024-12-31"), 100m, null, null), (D("2025-12-31"), 120m, 12m, 300m));
        n.Latest!.Quarters.Should().Be(0, "nach dem Jahresbericht kam nichts Neues");
    }

    [Fact]
    public void Die_letzten_zwoelf_Monate_sind_Jahr_plus_neue_minus_alte_Quartale()
    {
        (string, string, string?, string, decimal, string, string)[] Flow(string concept, decimal year, decimal now, decimal before) =>
        [
            (concept, "USD", "2025-01-01", "2025-12-31", year, "10-K", "2026-02-01"), (concept, "USD", "2026-01-01", "2026-09-30", now, "10-Q", "2026-10-30"),
            (concept, "USD", "2025-01-01", "2025-09-30", before, "10-Q", "2026-10-30"), (concept, "USD", "2026-07-01", "2026-09-30", 7, "10-Q", "2026-10-30"),
        ];
        var n = Read(Facts("us-gaap", [.. Flow("Revenues", 120, 100, 80), .. Flow("NetIncomeLoss", 12, 10, 8), .. Flow("NetCashProvidedByUsedInOperatingActivities", 20, 18, 14),
            ("OperatingIncomeLoss", "USD", "2025-01-01", "2025-12-31", 15, "10-K", "2026-02-01"), ("Assets", "USD", null, "2025-12-31", 300, "10-K", "2026-02-01"), ("Assets", "USD", null, "2026-09-30", 330, "10-Q", "2026-10-30")]));

        n.Latest!.End.Should().Be(D("2026-09-30"));
        n.Latest.Quarters.Should().Be(3);
        (n.Latest.Revenue, n.Latest.NetIncome, n.Latest.OperatingCash, n.Latest.Assets).Should().Be((140m, 14m, 24m, 330m));
        n.Latest.OperatingIncome.Should().BeNull("für die neuen Quartale fehlt der Wert; der alte Jahreswert passte nicht dazu");
    }

    [Fact]
    public void Wechselt_ein_Unternehmen_die_Kennzahl_bleibt_die_Reihe_vollstaendig()
    {
        var n = Read(Facts("us-gaap",
            ("SalesRevenueNet", "USD", "2017-01-01", "2017-12-31", 80, "10-K", "2018-02-01"), ("RevenueFromContractWithCustomerExcludingAssessedTax", "USD", "2018-01-01", "2018-12-31", 90, "10-K", "2019-02-01"),
            ("Revenues", "USD", "2018-01-01", "2018-12-31", 95, "10-K", "2019-02-01"), ("CostOfRevenue", "USD", "2018-01-01", "2018-12-31", 40, "10-K", "2019-02-01")));

        n.Years.Select(y => y.Revenue).Should().Equal(80m, 95m);
        n.Years[1].GrossProfit.Should().Be(55);
    }

    [Fact]
    public void Berichte_nach_IFRS_in_Euro_werden_gelesen()
    {
        var n = Read(Facts("ifrs-full",
            ("Revenue", "EUR", "2025-01-01", "2025-12-31", 36, "20-F", "2026-02-26"), ("ProfitLossAttributableToOwnersOfParent", "EUR", "2025-01-01", "2025-12-31", 7, "20-F", "2026-02-26"),
            ("Revenue", "USD", "2025-01-01", "2025-12-31", 40, "20-F", "2026-02-26"), ("Revenue", "EUR", "2024-01-01", "2024-12-31", 34, "20-F", "2025-02-26"), ("EntityCommonStockSharesOutstanding", "shares", null, "2025-12-31", 1200, "20-F", "2026-02-26")));

        (n.Currency, n.Years.Count, n.Years[^1].NetIncome, n.Shares).Should().Be(("EUR", 2, 7m, 1200m));
    }

    [Fact]
    public void Schulden_zaehlen_zusammen_und_fehlen_wenn_nichts_gemeldet_ist()
    {
        (string, string, string?, string, decimal, string, string) At(string concept, decimal value) => (concept, "USD", null, "2025-12-31", value, "10-K", "2026-02-01");
        var year = ("Revenues", "USD", (string?)"2025-01-01", "2025-12-31", 100m, "10-K", "2026-02-01");

        Read(Facts("us-gaap", year, At("LongTermDebtNoncurrent", 50), At("LongTermDebtCurrent", 5), At("CommercialPaper", 3), At("CashAndCashEquivalentsAtCarryingValue", 20), At("MarketableSecuritiesCurrent", 10)))
            .Latest.Should().Match<CompanyPeriod>(p => p.Debt == 58 && p.Cash == 30);
        Read(Facts("us-gaap", year, At("LongTermDebt", 55))).Latest!.Debt.Should().Be(55);
        Read(Facts("us-gaap", year)).Latest!.Debt.Should().BeNull();
    }

    [Fact]
    public void Aktienzahl_faellt_auf_den_letzten_Bericht_zurueck()
    {
        var n = Read(Facts("us-gaap", ("Revenues", "USD", "2025-01-01", "2025-12-31", 100, "10-K", "2026-02-01"), ("Revenues", "USD", "2023-01-01", "2023-12-31", 80, "10-K", "2026-02-01"),
            ("WeightedAverageNumberOfDilutedSharesOutstanding", "shares", "2023-01-01", "2023-12-31", 1100, "10-K", "2026-02-01"), ("WeightedAverageNumberOfDilutedSharesOutstanding", "shares", "2023-01-01", "2023-12-31", 110, "10-K", "2024-02-01"),
            ("WeightedAverageNumberOfDilutedSharesOutstanding", "shares", "2025-01-01", "2025-12-31", 1000, "10-K", "2026-02-01")));

        n.Shares.Should().Be(1000);
        n.Years.Select(y => y.DilutedShares).Should().Equal([1100m, 1000m], "die neueste Meldung rechnet Aktiensplits heraus");
    }

    [Fact]
    public void Eine_alte_Aktienzahl_auf_dem_Deckblatt_zaehlt_nicht() =>
        // Mit mehreren Aktiengattungen meldet das Deckblatt keine Gesamtzahl mehr; übrig bleibt eine jahrealte.
        Read(Facts("us-gaap", ("Revenues", "USD", "2025-01-01", "2025-12-31", 100, "10-K", "2026-02-01"), ("WeightedAverageNumberOfDilutedSharesOutstanding", "shares", "2025-01-01", "2025-12-31", 1000, "10-K", "2026-02-01"),
            ("EntityCommonStockSharesOutstanding", "shares", null, "2015-07-01", 50, "10-Q", "2015-07-20"))).Shares.Should().Be(1000);

    [Fact]
    public void Ohne_Umsatz_und_Gewinn_gibt_es_keine_Zahlen() => Read("""{"cik":1,"entityName":"Leer","facts":{}}""").Latest.Should().BeNull();

    [Fact]
    public void Die_Firmenliste_wird_ueber_Kuerzel_und_Namen_gefunden()
    {
        using var doc = JsonDocument.Parse("""{"0":{"cik_str":1067983,"ticker":"BRK-B","title":"BERKSHIRE HATHAWAY INC"},"1":{"cik_str":1000184,"ticker":"SAP","title":"SAP SE"},"2":{"cik_str":5,"ticker":"DUP","title":"DOPPELT AG"},"3":{"cik_str":6,"ticker":"DUQ","title":"DOPPELT Inc /DE/"},"4":{"cik_str":1067983,"ticker":"BRK-A","title":"BERKSHIRE HATHAWAY INC"}}""");
        var list = SecDirectory.Read(doc.RootElement);

        list.Find("BRKB", "BERKSHIRE HATHAWAY INC CLASS B", american: true).Should().Be(1067983);
        list.Find("SAP", "SAP", american: false).Should().Be(1000184);
        list.Find("SAP", "SAPPORO HOLDINGS", american: false).Should().BeNull("ein Kürzel gilt nur an der eigenen Börse");
        list.Find("X", "DOPPELT", american: false).Should().BeNull("zwei Firmen heißen so");
        SecDirectory.Parse(list.Write()).Find("BRKB", "", american: true).Should().Be(1067983);
    }
}
