using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Model;

namespace KryptoSteuer.Importers.Tests.Wealth;

/// <summary>Verlauf des Vermögens aus Buchungen und Tageskursen; alle Daten sind erfunden.</summary>
public class WealthHistoryTests
{
    private static readonly DateOnly Day0 = new(2026, 1, 5);
    private static readonly Asset Btc = new() { Symbol = "BTC", Class = AssetClass.Crypto };
    private static readonly Asset Sol = new() { Symbol = "SOL", Class = AssetClass.Crypto };
    private static readonly Asset Zzz = new() { Symbol = "ZZZ", Class = AssetClass.Crypto };
    private static readonly Asset Usdt = new() { Symbol = "USDT", Class = AssetClass.Stablecoin };
    private static readonly Asset Eur = new() { Symbol = "EUR", Class = AssetClass.Fiat };
    private static readonly Asset Etf = new() { Symbol = "WELT", Name = "Welt-ETF", Class = AssetClass.Etf };
    private static readonly Asset Fund = new() { Symbol = "XBTC", Name = "CoinShares Physical Bitcoin", Class = AssetClass.Etn };
    private static readonly Guid A = Guid.NewGuid();
    private static readonly Guid B = Guid.NewGuid();

    /// <summary>Kurse je Tag ab <see cref="Day0"/>; Bitcoin steigt täglich um 100.</summary>
    private static decimal? Price(string symbol, DateOnly day)
    {
        var i = day.DayNumber - Day0.DayNumber;
        return symbol switch { "BTC" => 1_000m + 100m * i, "SOL" => 10m, "USDT" => 1m, _ => null };
    }

    private static Transaction Tx(TransactionType type, int day, params (Asset Asset, decimal Amount)[] legs) => Tx(type, day, A, null, legs);

    /// <summary>Positive Mengen kommen herein, negative gehen hinaus.</summary>
    private static Transaction Tx(TransactionType type, int day, Guid account, (Asset Asset, decimal Amount)? fee, params (Asset Asset, decimal Amount)[] legs)
    {
        var list = legs.Select(l => new TransactionLeg { AssetId = l.Asset.Id, Amount = Math.Abs(l.Amount), Direction = l.Amount > 0 ? LegDirection.In : LegDirection.Out }).ToList();
        if (fee is { } f) list.Add(new TransactionLeg { AssetId = f.Asset.Id, Amount = f.Amount, Direction = LegDirection.Out, IsFee = true });
        return new Transaction { Type = type, TimestampUtc = new DateTimeOffset(Day0.AddDays(day), new TimeOnly(12, 0), TimeSpan.Zero), AccountId = account, Source = "test", Legs = list };
    }

    private static WealthPosition Now(Asset asset, decimal quantity, decimal? price, Guid? account = null, WealthClass c = WealthClass.Crypto) =>
        new(c, asset.Symbol, asset.Symbol, account ?? A, null, quantity, price, price * quantity, null, null, WealthBasis.Bookings, AssetId: asset.Id);

    private static WealthPosition Own(WealthClass c, decimal value, int day) =>
        new(c, "Eintrag", null, null, null, null, null, value, Day0.AddDays(day), null, WealthBasis.Manual, PossessionId: Guid.NewGuid());

    private static WealthHistoryInput Input(int days, IReadOnlyList<Transaction> transactions, params WealthPosition[] now) => new(
        transactions, new[] { Btc, Sol, Zzz, Usdt, Eur, Etf, Fund }.ToDictionary(a => a.Id), now, Day0.AddDays(days));

    private static WealthClassHistory Of(WealthHistory? history, WealthClass c = WealthClass.Crypto) => history!.Classes.Single(x => x.Class == c);

    private static WealthHistory? Build(WealthHistoryInput input) => new WealthHistoryBuilder(input).Build(Price);

    [Fact]
    public void Kursgewinn_und_eingezahltes_Geld_stehen_getrennt()
    {
        var h = Build(Input(3, [Tx(TransactionType.Buy, 0, A, (Eur, 1m), (Btc, 1m), (Eur, -1_000m)), Tx(TransactionType.Buy, 2, (Btc, 1m), (Eur, -1_200m))], Now(Btc, 2m, 1_350m)));

        h!.Start.Should().Be(Day0);
        Of(h).Values.Should().Equal(1_000m, 1_100m, 2_400m, 2_700m);
        // Die Gebühr kostet einen Euro, danach zählt nur der Kurs; heute gilt der laufende Kurs.
        Of(h).Gain.Should().Equal(-1m, 99m, 199m, 499m);
    }

    [Fact]
    public void Geschaetzter_Sparplan_zaehlt_ab_seinem_Tag_und_verdeckt_keinen_Kurs()
    {
        var plan = new WealthPosition(WealthClass.Crypto, "BTC", "BTC", A, null, null, null, 300m, Day0.AddDays(2), 300m, WealthBasis.Estimated, AssetId: Btc.Id);
        var h = Build(Input(3, [Tx(TransactionType.Buy, 0, (Btc, 1m), (Eur, -1_000m))], plan, Now(Btc, 1m, 1_300m)));
        Of(h).Values.Should().Equal(1_000m, 1_100m, 1_500m, 1_600m);
    }

    [Fact]
    public void Tausch_Futures_und_Ertraege_sind_keine_Einzahlung_Transfers_nach_aussen_schon()
    {
        var h = Build(Input(5,
        [
            Tx(TransactionType.Deposit, 0, (Usdt, 1_000m)), Tx(TransactionType.Trade, 1, (Sol, 50m), (Usdt, -500m)), Tx(TransactionType.FuturesPnL, 2, (Usdt, -100m)),
            Tx(TransactionType.Staking, 3, (Sol, 1m)), Tx(TransactionType.Withdrawal, 4, A, (Usdt, 5m), (Usdt, -200m)),
        ], Now(Usdt, 195m, 1m), Now(Sol, 51m, 10m)));

        Of(h).Values.Should().Equal(1_000m, 1_000m, 900m, 910m, 705m, 705m);
        Of(h).Gain.Should().Equal(0m, 0m, -100m, -90m, -95m, -95m);
    }

    [Fact]
    public void Transfer_zwischen_eigenen_Konten_aendert_nichts()
    {
        var out1 = Tx(TransactionType.Withdrawal, 1, (Btc, -1m));
        var input = Input(2, [Tx(TransactionType.Buy, 0, (Btc, 1m), (Eur, -1_000m)), out1], Now(Btc, 1m, 1_200m, B)) with { OwnTransfers = new Dictionary<Guid, Guid> { [out1.Id] = B } };
        Of(Build(input)).Values.Should().Equal(1_000m, 1_100m, 1_200m);
        Of(Build(input)).Gain.Should().Equal(0m, 100m, 200m);

        // Auch wenn schon vor dem Übertrag Tagesstände festgehalten wurden, zählt der Coin nur einmal.
        var early = input with { Snapshots = [new() { Day = Day0, Class = WealthClass.Crypto, ValueEur = 1_000m }] };
        Of(Build(early)).Values.Should().Equal(1_000m, 1_100m, 1_200m);
        Of(Build(early)).Gain.Should().Equal(0m, 100m, 200m);

        input = input with { OwnTransfers = null, Transactions = [.. input.Transactions, Tx(TransactionType.Deposit, 1, B, null, (Btc, 1m))] };
        Of(Build(input)).Gain.Should().Equal(0m, 100m, 200m);
    }

    [Fact]
    public void Fehlende_Zugaenge_ergeben_keinen_negativen_Bestand_und_keinen_Gewinn()
    {
        // Verkauf ohne Kauf: Die Coins waren da, sonst hätte es den Verkauf nicht gegeben.
        var h = Build(Input(2, [Tx(TransactionType.Trade, 0, (Usdt, 1_000m), (Btc, -1m)), Tx(TransactionType.Buy, 1, (Btc, 1m), (Eur, -1_100m))], Now(Usdt, 1_000m, 1m), Now(Btc, 1m, 1_200m)));
        Of(h).Values.Should().Equal(1_000m, 2_100m, 2_200m);
        Of(h).Gain.Should().Equal(0m, 0m, 100m);

        // Anfangsbestand laut Quelldatei zählt ab seinem Tag.
        var opening = Input(1, [Tx(TransactionType.Buy, 0, (Btc, 1m), (Eur, -1_000m))], Now(Btc, 1m, 1_100m), Now(Sol, 5m, 10m)) with
        {
            Openings = [new OpeningBalance(A, Sol.Id, 5m, new DateTimeOffset(Day0, new TimeOnly(12, 0), TimeSpan.Zero)), new OpeningBalance(A, Sol.Id, 9m, new DateTimeOffset(Day0, new TimeOnly(12, 0), TimeSpan.Zero), Origin: OpeningOrigin.ReviewedBooking)],
        };
        Of(Build(opening)).Values.Should().Equal(1_050m, 1_150m);
    }

    [Fact]
    public void Nach_der_letzten_Buchung_gilt_der_heutige_Bestand_ohne_dass_er_als_Gewinn_zaehlt()
    {
        var h = Build(Input(3, [Tx(TransactionType.Buy, 1, (Btc, 1m), (Eur, -1_100m))], Now(Btc, 3m, 1_300m)));
        Of(h).Values.Should().Equal(1_100m, 3_600m, 3_900m);
        Of(h).Gain.Should().Equal(0m, 100m, 400m);
    }

    [Fact]
    public void Coin_ohne_Kurs_zaehlt_nicht_mit_und_wird_genannt()
    {
        var h = Build(Input(2, [Tx(TransactionType.Deposit, 0, (Usdt, 100m)), Tx(TransactionType.Trade, 1, (Zzz, 7m), (Usdt, -40m))], Now(Usdt, 60m, 1m), Now(Zzz, 7m, null)));
        Of(h).Values.Should().Equal(100m, 60m, 60m);
        Of(h).Gain.Should().Equal(0m, 0m, 0m);
        h!.WithoutPrice.Should().Equal("ZZZ");

        // Ein Kurs aus den Buchungen hilft aus; kommt er erst später, ist sein Auftauchen kein Gewinn.
        var later = Input(3, [Tx(TransactionType.Deposit, 0, (Zzz, 7m))], Now(Zzz, 7m, 3m)) with { Quotes = new Dictionary<Guid, IReadOnlyList<Quote>> { [Zzz.Id] = [new Quote(2m, Day0.AddDays(1))] } };
        Of(Build(later)).Values.Should().Equal(0m, 14m, 14m, 21m);
        Of(Build(later)).Gain.Should().Equal(0m, 0m, 0m, 7m);
        Build(later)!.WithoutPrice.Should().BeEmpty();
    }

    [Fact]
    public void Wertpapiere_folgen_dem_letzten_Kurs_Fonds_auf_einen_Coin_dem_Coin()
    {
        var h = Build(Input(3,
        [
            Tx(TransactionType.Buy, 0, (Etf, 10m), (Eur, -100m)), Tx(TransactionType.Sell, 2, (Etf, -5m), (Eur, 60m)), Tx(TransactionType.Dividend, 2, (Eur, 3m)),
            Tx(TransactionType.Buy, 0, (Fund, 10m), (Eur, -100m)),
        ], Now(Etf, 5m, 12m, c: WealthClass.Securities), Now(Fund, 10m, 13m, c: WealthClass.Securities)));

        Of(h, WealthClass.Securities).Values.Should().Equal(200m, 210m, 180m, 190m);
        Of(h, WealthClass.Securities).Gain.Should().Equal(0m, 10m, 40m, 50m);
        h!.Classes.Should().ContainSingle();
    }

    [Fact]
    public void Uebrige_Bereiche_kommen_aus_den_festgehaltenen_Staenden_und_zaehlen_nicht_als_Gewinn()
    {
        var input = Input(3, [Tx(TransactionType.Buy, 0, (Btc, 1m), (Eur, -1_000m))], Now(Btc, 1m, 1_300m), Own(WealthClass.Crypto, 50m, 2), Own(WealthClass.Cash, 400m, 3), Own(WealthClass.Debt, 30m, 1)) with
        {
            Snapshots =
            [
                new WealthSnapshot { Day = Day0.AddDays(1), Class = WealthClass.Cash, ValueEur = 300m }, new WealthSnapshot { Day = Day0.AddDays(1), Class = WealthClass.Debt, ValueEur = -30m },
                new WealthSnapshot { Day = Day0.AddDays(1), Class = WealthClass.Crypto, ValueEur = 9_999m },
            ],
        };
        var h = Build(input);
        Of(h, WealthClass.Cash).Values.Should().Equal(null, 300m, 300m, 400m);
        Of(h, WealthClass.Cash).Gain.Should().BeNull();
        Of(h, WealthClass.Debt).Values.Should().Equal(null, -30m, -30m, -30m);
        // Von Hand eingetragene Coins zählen ab dem Tag ihres Werts oder nach den festgehaltenen Summen.
        Of(h).Values.Should().Equal(1_000m, 1_100m, 1_250m, 1_350m);
        Of(h).Gain.Should().Equal(0m, 100m, 200m, 300m);
        Of(Build(input with { Manual = new Dictionary<WealthClass, IReadOnlyList<SeriesPoint>> { [WealthClass.Crypto] = [new(Day0.AddDays(1), 20m)] } })).Values.Should().Equal(1_000m, 1_120m, 1_220m, 1_350m);
        // Vor dem ersten festgehaltenen Stand ist der Wert unbekannt, nicht 0: Dann zählt der Eintrag ab seinem Tag.
        var early = Input(3, [Tx(TransactionType.Buy, 0, (Btc, 1m), (Eur, -1_000m))], Now(Btc, 1m, 1_300m), Own(WealthClass.Crypto, 50m, 0));
        Of(Build(early with { Manual = new Dictionary<WealthClass, IReadOnlyList<SeriesPoint>> { [WealthClass.Crypto] = [new(Day0.AddDays(1), 20m)] } })).Values.Should().Equal(1_050m, 1_120m, 1_220m, 1_350m);
    }

    [Fact]
    public void Ohne_Buchungen_beginnt_der_Verlauf_mit_dem_ersten_festgehaltenen_Stand()
    {
        Build(Input(3, [])).Should().BeNull();
        var h = Build(Input(3, [], Own(WealthClass.Metals, 70m, 1)) with { Snapshots = [new WealthSnapshot { Day = Day0.AddDays(2), Class = WealthClass.Metals, ValueEur = 60m }] });
        h!.Start.Should().Be(Day0.AddDays(2));
        Of(h, WealthClass.Metals).Values.Should().Equal(60m, 70m);
        // Eine frisch angebundene Börse ohne eine einzige Buchung zählt ab dem ersten Stand.
        var live = Build(Input(3, [], Now(Btc, 1m, 1_300m)) with { Snapshots = [new WealthSnapshot { Day = Day0.AddDays(2), Class = WealthClass.Crypto, ValueEur = 1m }] });
        Of(live).Values.Should().Equal(1_200m, 1_300m);
    }

    [Fact]
    public void Gefragt_werden_nur_Kurse_der_Tage_an_denen_ein_Coin_eine_Rolle_spielt()
    {
        var builder = new WealthHistoryBuilder(Input(9,
        [
            Tx(TransactionType.Deposit, 1, (Usdt, 100m)), Tx(TransactionType.Trade, 3, (Sol, 5m), (Usdt, -50m)), Tx(TransactionType.Trade, 5, (Usdt, 60m), (Sol, -5m)),
            Tx(TransactionType.Buy, 4, B, null, (Fund, 1m), (Eur, -10m)),
        ], Now(Usdt, 110m, 1m), Now(Fund, 1m, 10m, B, WealthClass.Securities)));
        builder.Needs.Should().BeEquivalentTo(new Dictionary<string, (DateOnly, DateOnly)>
        {
            ["USDT"] = (Day0.AddDays(1), Day0.AddDays(9)), ["SOL"] = (Day0.AddDays(3), Day0.AddDays(5)), ["BTC"] = (Day0.AddDays(4), Day0.AddDays(9)),
        });
    }

    [Fact]
    public void Offene_Futures_zaehlen_erst_ab_der_ersten_Aufzeichnung_als_Gewinn_oder_Verlust()
    {
        WealthPosition Open(decimal value) => new(WealthClass.Crypto, "Offene Futures", null, A, null, value, 1m, value, null, null, WealthBasis.OpenFutures, Coin: "USDT", CoinPerUnit: 1m);
        var input = Input(3, [Tx(TransactionType.Deposit, 0, (Usdt, 1_000m))], Now(Usdt, 1_000m, 1m), Open(-150m));

        var today = Of(Build(input));
        today.Values.Should().Equal(1_000m, 1_000m, 1_000m, 850m);
        today.Gain.Should().Equal([0m, 0m, 0m, 0m], "wann der Verlust entstand, ist unbekannt");

        var recorded = Of(Build(input with { OpenFutures = [new(Day0.AddDays(1), -100m)] }));
        recorded.Values.Should().Equal(1_000m, 900m, 900m, 850m);
        recorded.Gain.Should().Equal(0m, 0m, 0m, -50m);

        var unknown = Of(Build(Input(3, input.Transactions, Now(Usdt, 1_000m, 1m)) with { OpenFutures = [new(Day0.AddDays(1), -100m)], OpenFuturesKnown = false }));
        unknown.Values.Should().Equal(1_000m, 900m, 900m, 1_000m);
        unknown.Gain.Should().Equal([0m, 0m, 0m, 0m], "eine nicht erreichbare Börse ist kein Gewinn");
    }

    [Fact]
    public void Verworfene_Buchungen_zaehlen_nicht()
    {
        var ignored = Tx(TransactionType.Deposit, 1, (Btc, 5m));
        ignored.Status = TransactionStatus.Ignored;
        Of(Build(Input(2, [Tx(TransactionType.Buy, 0, (Btc, 1m), (Eur, -1_000m)), ignored], Now(Btc, 1m, 1_200m)))).Values.Should().Equal(1_000m, 1_100m, 1_200m);
    }
}
