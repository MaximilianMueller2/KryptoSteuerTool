using System.Globalization;
using System.Text;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Application.Tax;
using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Bitget;
using KryptoSteuer.TaxEngine.Engine;
using KryptoSteuer.TaxEngine.Model;
using KryptoSteuer.TaxEngine.Pricing;
using Microsoft.Extensions.Time.Testing;

namespace KryptoSteuer.Importers.Tests.Bitget;

/// <summary>
/// Spot und Futures zusammen: Der Bestand laut Steuerberechnung, der Bestand unter „Vermögen“ und der Kontostand am Ende der Dateien müssen gleich sein.
/// Alle Daten sind erfunden.
/// </summary>
public class BitgetAreasTests
{
    private readonly InMemoryImportStore _store = new();
    private readonly ImportService _service;
    private readonly List<(string Time, string Line)> _spot = [], _futures = [];
    private int _seq;

    public BitgetAreasTests() =>
        _service = new ImportService([new BitgetCsvImporter(), new BitgetApiImporter()], _store, new FakeTimeProvider(new DateTimeOffset(2026, 12, 26, 12, 0, 0, TimeSpan.Zero)));

    private static DateTimeOffset Utc(string text) => DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);

    private (string Id, string Local) Stamp(string utc)
    {
        var time = Utc(utc);
        return ($"\t{((time - BitgetOrderId.Epoch).Ticks / TimeSpan.TicksPerMillisecond << 22) + ++_seq}", $"{time.AddHours(1):yyyy-MM-dd HH:mm:ss}");
    }

    private void Spot(string utc, string coin, string type, string amount, string available, string fee = "0")
    {
        var (id, local) = Stamp(utc);
        _spot.Add((utc, $"{id},{local},{coin},{type},{amount},{fee},{available}"));
    }

    private void Buy(string utc, string usdt, string available)
    {
        Spot(utc, "USDT", "Buy", usdt, available);
        Spot(utc, "EUR", "Sell", "-" + usdt, "0");
    }

    private void Futures(string utc, string type, string amount, string balance, string fee = "0", string coin = "USDT")
    {
        var (id, local) = Stamp(utc);
        _futures.Add((utc, $"{id},{local},{coin},ABCUSDT,Crossed,{type},{amount},{fee},{balance}"));
    }

    private async Task ImportAsync()
    {
        await One("Export spot transactions.csv", "order,Date,Coin,Type,Amount,Fee,Available", _spot);
        await One("Exported_USDT-M_Futures_transactions.csv", "Order,Date,Coin,Futures,Margin Mode,Type,Amount,Fee,Wallet balance", _futures);

        async Task One(string name, string header, List<(string Time, string Line)> rows)
        {
            if (rows.Count == 0) return;
            var text = "\uFEFF" + header + "\r\n" + string.Join("\r\n", rows.Select(r => r.Line).Reverse()) + "\r\n";
            var run = await _service.PreviewAsync(new ImportInput(name, Encoding.UTF8.GetBytes(text)), _store.AccountId, null, CancellationToken.None);
            (await _service.CommitAsync(run.Id, CancellationToken.None)).Report.Errors.Should().BeEmpty();
        }
    }

    private IReadOnlyList<OpeningBalance> Openings(params Transaction[] other)
    {
        var reader = new BitgetOpeningBalances();
        return OpeningBalances.Build([reader], [.. _store.RawRecords.Select(r => new AccountRawRecord(_store.AccountId, r))], [.. _store.Transactions, .. other],
            _store.Assets.ToDictionary(a => a.Id), []).Where(o => o.AssetId == Usdt.Id).ToList();
    }

    private Asset Usdt => _store.Assets.Single(a => a.Symbol == "USDT");

    /// <summary>Bestand laut Steuer und laut „Vermögen“; beide müssen dasselbe sagen.</summary>
    private (decimal Held, TaxEngineResult Result) Held(params Transaction[] other)
    {
        var openings = Openings(other);
        var assets = _store.Assets.ToDictionary(a => a.Id);
        List<Transaction> all = [.. _store.Transactions, .. other];
        var prices = new InMemoryPriceBook().Add(Usdt.Id, Utc("2025-01-01T00:00:00"), 0.9m, "EZB");
        for (var day = Utc("2025-01-02T00:00:00"); day < Utc("2026-12-31T00:00:00"); day = day.AddDays(1)) prices.Add(Usdt.Id, day, 0.9m, "EZB");
        var result = TaxCalculator.Calculate(TaxEngineInput.Create(all, _store.Assets, prices) with { Openings = openings });
        var stock = WealthBuilder.CoinStock(all, assets, openings, null).Where(s => s.Key.Asset == Usdt.Id).Sum(s => s.Value);
        var held = result.Holdings.GetValueOrDefault((_store.AccountId, Usdt.Id));
        stock.Should().Be(held, "Vermögen und Steuer zeigen denselben Bestand");
        return (held, result);
    }

    [Fact]
    public async Task Bestand_ist_das_was_nach_den_Futures_Verlusten_uebrig_blieb()
    {
        Buy("2026-01-05T10:00:00", "1000", "1000");
        Spot("2026-01-05T11:00:00", "USDT", "Transfer out", "-800", "200");
        Futures("2026-01-05T11:00:01", "trans_from_exchange", "800", "800");
        Futures("2026-01-06T11:00:00", "open_long", "0", "799", "-1");
        Futures("2026-01-06T12:00:00", "adjust_down_leverage_long_transfer_in", "50", "799");
        Futures("2026-01-06T16:00:00", "contract_margin_settle_fee", "-4", "795");
        Futures("2026-01-08T11:00:00", "close_long", "-600", "194", "-1");
        Futures("2026-01-09T11:00:00", "trans_to_exchange", "-94", "100");
        Spot("2026-01-09T11:00:01", "USDT", "Transfer in", "94", "294");
        await ImportAsync();

        Openings().Should().BeEmpty("die Kontostände gehen mit den Buchungen genau auf");
        Held().Held.Should().Be(394m, "200 + 94 im Spot-Bereich, 100 im Futures-Bereich");
    }

    [Fact]
    public async Task Guthaben_das_schon_vor_dem_Export_in_Futures_lag_wird_erkannt()
    {
        Spot("2026-01-05T10:00:00", "USDT", "Buy", "10", "60"); // 50 lagen schon da
        Spot("2026-01-05T10:00:00", "XRP", "Sell", "-5", "0");
        Futures("2026-01-05T09:00:00", "close_long", "-100", "300"); // 400 lagen schon da
        Futures("2026-01-06T09:00:00", "close_long", "-250", "50");
        await ImportAsync();

        Openings().Select(o => (o.Origin, o.Quantity)).Should().BeEquivalentTo([(OpeningOrigin.FuturesWallet, 400m), (OpeningOrigin.BeforeExport, 50m)]);
        Held().Held.Should().Be(110m);
    }

    [Fact]
    public async Task Verluste_vor_dem_Futures_Export_verschwinden_aus_dem_Bestand_und_werden_genannt()
    {
        // Der Spot-Export reicht weiter zurück als der Futures-Export.
        Buy("2025-01-05T10:00:00", "3000", "3000");
        Spot("2025-02-05T10:00:00", "USDT", "Transfer out", "-2500", "500");
        Futures("2025-12-24T10:00:00", "close_short", "20", "120");
        await ImportAsync();

        var (held, result) = Held();
        held.Should().Be(620m);
        result.Disposals.Should().BeEmpty("wann und wofür die Coins weggingen, ist nicht bekannt");
        var hint = result.Findings.Should().ContainSingle().Subject;
        hint.Should().BeEquivalentTo(new { Kind = FindingKind.MissingFutures, Quantity = (decimal?)2400m });
        hint.Message.Should().Contain("Zwischen dem 05.02.2025 und dem 24.12.2025");
        OpenPoints.Count(result.Findings).Should().Be(0, "der Hinweis hält den Report nicht auf");
    }

    [Fact]
    public async Task Was_eine_andere_Quelle_belegt_zaehlt_nicht_doppelt()
    {
        Buy("2025-01-05T10:00:00", "3000", "3000");
        Spot("2025-02-05T10:00:00", "USDT", "Transfer out", "-2500", "500");
        Futures("2025-12-24T10:00:00", "close_short", "20", "120");
        await ImportAsync();
        var loss = new Transaction
        {
            Id = Guid.NewGuid(), Type = TransactionType.FuturesPnL, TimestampUtc = Utc("2025-10-01T10:00:00"), AccountId = _store.AccountId, Source = "andere", ExternalId = "1",
            Legs = [new TransactionLeg { AssetId = Usdt.Id, Direction = LegDirection.Out, Amount = 2300 }],
        };

        var (held, result) = Held(loss);
        held.Should().Be(620m);
        result.Findings.Should().ContainSingle().Which.Quantity.Should().Be(100m);
    }

    [Fact]
    public async Task Zugang_aus_Funding_oder_Earn_ist_kein_Futures_Gewinn_und_geht_nicht_verloren()
    {
        Futures("2026-01-05T09:00:00", "trans_from_exchange", "0", "0");
        Spot("2026-01-05T10:00:00", "USDT", "Transfer in", "500", "500");
        Spot("2026-01-05T12:00:00", "USDT", "Transfer out", "-500", "0");
        Futures("2026-01-05T12:00:01", "trans_from_exchange", "500", "500");
        Spot("2026-02-05T12:00:00", "USDT", "Transfer in", "100", "100");
        Buy("2026-02-06T12:00:00", "5", "105");
        await ImportAsync();

        Openings().Select(o => (o.Origin, o.Quantity)).Should().Equal((OpeningOrigin.OtherArea, 500m), (OpeningOrigin.OtherArea, 100m));
        Held().Held.Should().Be(605m);
    }

    [Fact]
    public async Task Fehlen_mittendrin_Zeilen_im_Futures_Export_stimmt_der_Bestand_trotzdem()
    {
        Buy("2026-01-05T10:00:00", "1000", "1000");
        Spot("2026-01-05T11:00:00", "USDT", "Transfer out", "-1000", "0");
        Futures("2026-01-05T11:00:01", "trans_from_exchange", "1000", "1000");
        Futures("2026-03-05T11:00:00", "close_long", "10", "410"); // 600 fehlen
        Futures("2026-05-05T11:00:00", "close_long", "10", "720"); // 300 zu viel
        await ImportAsync();

        var (held, result) = Held();
        held.Should().Be(720m);
        result.Findings.Should().ContainSingle().Which.Quantity.Should().Be(600m);
        result.Openings.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Quantity = 300m, Origin = OpeningOrigin.FuturesWallet });
    }
}
