using System.Text.Json;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Importers.Scalable;

namespace KryptoSteuer.Importers.Tests.Scalable;

/// <summary>Antworten von „sc“ nach dem Aufbau im offenen Quelltext (1.5.1); alle Werte sind erfunden.</summary>
public class ScalableCliTests
{
    private const string Cash = """{"ok":true,"command":"broker cash-breakdown","data":{"account_id":"x","result":{"cash_balance":"125.40","buying_power":"300","loaned":null}}}""";

    private static string Holdings(string items, string crypto = "[]") =>
        "{\"ok\":true,\"command\":\"broker holdings\",\"data\":{\"account_id\":\"x\",\"result\":{\"count\":1,\"items\":[" + items + "],\"crypto_items\":" + crypto + "}}}";

    private const string Etf = """{"kind":"security","isin":"IE00B4L5Y983","name":"Welt-ETF","security_type":"ETF","quantity":"2.5","pending_quantity":"0","fifo_price":"90","valuation":"250.00","valuation_currency":"EUR","quote_mid_price":"100.10","quote_currency":"EUR","quote_timestamp_utc":"2026-12-29T11:00:00Z","quote_is_outdated":false}""";

    private static ScalableReport Read(string holdings, string cash = Cash, string? transactions = null, string? quotes = null) =>
        ScalableCli.Read(Json(holdings), Json(cash), transactions is null ? null : Json(transactions), quotes is null ? null : Json(quotes));

    private static JsonElement Json(string text) => JsonDocument.Parse(text).RootElement.Clone();

    [Fact]
    public void Depot_Guthaben_und_Kurse_kommen_mit_ihrem_Zeitpunkt()
    {
        var r = Read(Holdings(Etf));

        r.CashEur.Should().Be(125.40m, "Kaufkraft mit Kredit ist kein Guthaben");
        r.Papers.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Isin = "IE00B4L5Y983", Quantity = 2.5m, EurPrice = 100m, CostPrice = 90m });
        r.Quotes.Should().ContainSingle().Which.AtUtc.Should().Be(new DateTimeOffset(2026, 12, 29, 11, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void Fehlende_oder_fremde_Kurse_bleiben_offen_und_leere_Zeilen_fallen_weg()
    {
        var r = Read(Holdings("""{"isin":"US0378331005","name":"Apfel","security_type":"STOCK","quantity":"1","valuation":null,"quote_mid_price":"200","quote_currency":"USD"},{"isin":"US5949181045","name":"Weg","quantity":"0"}"""));

        r.Papers.Should().ContainSingle().Which.EurPrice.Should().BeNull();
        r.Quotes.Should().BeEmpty();
    }

    [Fact]
    public void Der_Kurs_einer_Anleihe_in_Prozent_wird_nie_zum_Stueckpreis()
    {
        const string bond = """{"isin":"DE0001102580","name":"Bund","security_type":"BOND","quantity":"1000","fifo_price":"98","valuation":VALUE,"valuation_currency":"EUR","quote_mid_price":"97.5","quote_currency":"EUR","quote_timestamp_utc":"2026-12-29T11:00:00Z"}""";

        Read(Holdings(bond.Replace("VALUE", "\"975\""))).Papers[0].EurPrice.Should().Be(0.975m);
        var open = Read(Holdings(bond.Replace("VALUE", "null")));
        open.Papers[0].EurPrice.Should().BeNull();
        open.Quotes.Should().BeEmpty();
    }

    [Fact]
    public void Coins_zaehlen_nur_einmal()
    {
        const string crypto = """[{"kind":"crypto","ticker":"BTC","position":{"filled":"0.1"},"etp_positions":[{"isin":"IE00B4L5Y983","name":"Doppelt","position":{"filled":"2.5"}},{"isin":"XS2940466316","name":"Bitcoin ETP","position":{"filled":"3"}}]},{"kind":"crypto","ticker":"eth","position":{"filled":"0.5"},"etp_positions":[]}]""";

        var r = Read(Holdings(Etf, crypto));

        r.Papers.Select(p => (p.Isin, p.Quantity)).Should().Equal(("IE00B4L5Y983", 2.5m), ("XS2940466316", 3m));
        r.Coins.Should().Equal(new Dictionary<string, decimal> { ["ETH"] = 0.5m });
    }

    [Fact]
    public void Kurse_fremder_Papiere_gelten_nur_in_Euro_und_mit_Status_ok()
    {
        const string quotes = """{"ok":true,"command":"quotes","data":{"requested_quote_source":"CONSOLIDATED","items":[{"isin":"DE0007164600","security_type":"STOCK","status":"ok","quote":{"mid_price":"210.5","currency":"EUR","timestamp_utc":"2026-12-29T10:00:00Z","is_outdated":false}},{"isin":"US0378331005","status":"ok","quote":{"mid_price":"250","currency":"USD","timestamp_utc":"2026-12-29T10:00:00Z"}},{"isin":"XX","status":"not_found","quote":null}]}}""";

        Read(Holdings(""), quotes: quotes).Quotes.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Isin = "DE0007164600", EurPrice = 210.5m });
    }

    [Fact]
    public void Nur_ausgefuehrte_Kaeufe_und_Verkaeufe_zaehlen_als_Bewegung()
    {
        static string T(string type, string status, string cancelled = "false") => $$"""{"summary_type":"{{type}}","status":"{{status}}","is_cancellation":{{cancelled}},"last_event_datetime":"2026-12-28T09:00:00Z"}""";
        var items = string.Join(",", T("BrokerSecurityTransactionSummary", "SETTLED"), T("BrokerSecurityTransactionSummary", "CANCELLED"), T("BrokerSecurityTransactionSummary", "SETTLED", "true"), T("BrokerCashTransactionSummary", "SETTLED"));

        Read(Holdings(""), transactions: "{\"ok\":true,\"data\":{\"result\":{\"items\":[" + items + "]}}}").Trades.Should().ContainSingle();
    }

    [Theory]
    [InlineData("""{"ok":false,"command":"x","error":{"code":"refresh_relogin_required","message":"geheim"}}""", "Anmeldung bei Scalable ist abgelaufen")]
    [InlineData("""{"ok":true,"data":{}}""", "unerwartet geantwortet")]
    [InlineData("""[]""", "unerwartet geantwortet")]
    public void Stoerungen_werden_verstaendlich(string holdings, string expected) =>
        FluentActions.Invoking(() => Read(holdings)).Should().Throw<ExchangeSyncException>().Which.Message.Should().Contain(expected).And.NotContain("geheim");

    [Fact]
    public void Ohne_Guthaben_gilt_der_Stand_nicht()
    {
        FluentActions.Invoking(() => Read(Holdings(Etf), """{"ok":true,"data":{"result":{"cash_balance":null}}}""")).Should().Throw<ExchangeSyncException>().WithMessage("*kein Guthaben*");
        ScalableCli.ProblemOf("<b>x</b>").Should().NotContain("<b>");
    }
}
