using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Model;

namespace KryptoSteuer.Importers.Tests.Wealth;

/// <summary>Zusammenstellung des Cockpits; alle Daten sind erfunden.</summary>
public class WealthBuilderTests
{
    private static readonly DateTimeOffset T0 = new(2026, 1, 5, 12, 0, 0, TimeSpan.Zero);
    private static readonly Asset Btc = new() { Symbol = "BTC", Name = "Bitcoin", Class = AssetClass.Crypto };
    private static readonly Asset Zzz = new() { Symbol = "ZZZ", Class = AssetClass.Crypto };
    private static readonly Asset Eur = new() { Symbol = "EUR", Class = AssetClass.Fiat };
    private static readonly Asset Etf = new() { Symbol = "WELT", Name = "Welt-ETF", Class = AssetClass.Etf, Isin = "IE0000000001" };
    private readonly Account _exchange = new() { Name = "Börse", Type = AccountType.Exchange, Platform = "Bitget" };
    private readonly Account _broker = new() { Name = "Broker", Type = AccountType.Broker, Platform = "TradeRepublic" };

    private static LotRecord Lot(Account a, Asset asset, decimal quantity, decimal cost) => new(
        Guid.NewGuid(), 1, a.Id, asset.Id, T0, DateOnly.FromDateTime(T0.Date), quantity, quantity, cost, cost, TaxRegime.Alt, new DateOnly(2027, 1, 6), LotKind.Purchase, Guid.NewGuid(), null);

    private static Transaction Coins(Account a, Asset asset, decimal quantity, TransactionType type = TransactionType.Deposit, int day = 0) => new()
    {
        Type = type, TimestampUtc = T0.AddDays(day), AccountId = a.Id, Source = "test",
        Legs = [new() { AssetId = asset.Id, Amount = Math.Abs(quantity), Direction = quantity > 0 ? LegDirection.In : LegDirection.Out }],
    };

    private Transaction Trade(TransactionType type, decimal quantity, decimal eur, int day, decimal fee = 0, TransactionStatus status = TransactionStatus.Ok)
    {
        var buy = type == TransactionType.Buy;
        List<TransactionLeg> legs =
        [
            new() { AssetId = Etf.Id, Amount = quantity, Direction = buy ? LegDirection.In : LegDirection.Out },
            new() { AssetId = Eur.Id, Amount = eur, Direction = buy ? LegDirection.Out : LegDirection.In },
        ];
        if (fee > 0) legs.Add(new() { AssetId = Eur.Id, Amount = fee, Direction = LegDirection.Out, IsFee = true });
        return new Transaction { Type = type, TimestampUtc = T0.AddDays(day), AccountId = _broker.Id, Source = "test", Status = status, Legs = legs };
    }

    private WealthInput Input(
        IReadOnlyList<LotRecord>? lots = null, IReadOnlyList<Transaction>? transactions = null, Dictionary<string, decimal>? live = null,
        IReadOnlyList<ReviewFinding>? findings = null, Dictionary<Guid, Quote>? quotes = null, IReadOnlyList<Possession>? possessions = null) => new(
        [_exchange, _broker],
        new TaxEngineResult(lots ?? [], [], [], [], [], [], findings ?? [], new Dictionary<(Guid, Guid), decimal>()),
        transactions ?? [], new[] { Btc, Zzz, Eur, Etf }.ToDictionary(a => a.Id),
        live is null ? new Dictionary<Guid, IReadOnlyDictionary<string, decimal>>() : new() { [_exchange.Id] = live },
        s => s switch { "BTC" => 50_000m, "EUR" => 1m, _ => null }, quotes ?? [], possessions ?? []);

    private static WealthPosition Only(WealthInput input, WealthClass c) => WealthBuilder.Build(input).Groups.Single(g => g.Class == c).Positions.Should().ContainSingle().Subject;

    [Fact]
    public void Dollar_auf_einer_Boerse_sind_Geld_und_kein_Coin()
    {
        var input = Input(live: new() { ["USD"] = 200m }) with { LivePrice = s => s == "USD" ? 0.9m : null };
        Only(input, WealthClass.Cash).Should().BeEquivalentTo(new { Symbol = "USD", Quantity = 200m, ValueEur = 180m, Coin = (string?)null });
    }

    [Fact]
    public void Edelmetall_folgt_dem_Kurs_und_bleibt_ohne_ihn_offen()
    {
        var today = new DateOnly(2026, 12, 29);
        Possession ring = new() { Name = "Ring", Class = WealthClass.Metals, ValueEur = 0m, ValuedOn = new(2025, 1, 1), Metal = Metal.Gold, Weight = 10m, Unit = WeightUnit.Gram, Fineness = 585m };
        WealthPosition With(MetalPrice? price) => Only(Input(possessions: [ring]) with { Today = today, Metals = price is null ? new Dictionary<Metal, MetalPrice>() : new() { [Metal.Gold] = price } }, WealthClass.Metals);

        With(new(100m, today)).Should().BeEquivalentTo(new { Quantity = 5.85m, PriceEur = 100m, ValueEur = 585m, ValuedOn = (DateOnly?)null, Basis = WealthBasis.Manual, Metal = new MetalWeight(Metal.Gold, 10m, WeightUnit.Gram, 585m) });
        With(new(90m, new(2026, 12, 24))).ValuedOn.Should().Be(new DateOnly(2026, 12, 24));
        With(null).ValueEur.Should().BeNull("ein fehlender Kurs ist nie 0");
    }

    [Fact]
    public void Kredit_mit_Rate_zaehlt_mit_der_Restschuld_von_heute()
    {
        Possession loan = new() { Name = "Auto", Class = WealthClass.Debt, ValueEur = 1_000m, ValuedOn = new(2026, 1, 31), LoanRate = 12m, LoanPayment = 500m };
        var input = Input(possessions: [loan]) with { Today = new(2026, 3, 1) };
        Only(input, WealthClass.Debt).Should().BeEquivalentTo(new { ValueEur = 510m, ValuedOn = (DateOnly?)null, Loan = new LoanTerms(12m, 500m, new(2026, 4, 30), 5.25m) });
        WealthBuilder.Build(input).Groups.Single().ValueEur.Should().Be(-510m);
        // Ohne Rate bleibt der eingetragene Stand mit seinem Tag.
        loan.LoanPayment = null;
        Only(input, WealthClass.Debt).Should().BeEquivalentTo(new { ValueEur = 1_000m, ValuedOn = new DateOnly(2026, 1, 31), Loan = (LoanTerms?)null });
    }

    [Fact]
    public void Kontostand_der_Boerse_ersetzt_die_Buchungen_und_behaelt_den_Kaufpreis()
    {
        var groups = WealthBuilder.Build(Input([Lot(_exchange, Btc, 0.5m, 20_000m)], live: new() { ["BTC"] = 0.501m, ["EUR"] = 100m })).Groups;

        groups.Select(g => (g.Class, g.ValueEur)).Should().Equal((WealthClass.Crypto, 25_050m), (WealthClass.Cash, 100m));
        groups[0].Positions.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Quantity = 0.501m, CostEur = 20_000m, Basis = WealthBasis.Exchange, Name = "Bitcoin" });
    }

    [Fact]
    public void Ueberzogenes_Konto_mindert_das_Vermoegen_und_fremde_Waehrung_ist_nie_ein_Coin()
    {
        var bank = new Account { Name = "Giro", Type = AccountType.Bank, Platform = "ING" };
        var input = Input() with
        {
            Accounts = [bank], CashOnly = new HashSet<Guid> { bank.Id },
            Live = new Dictionary<Guid, IReadOnlyDictionary<string, decimal>> { [bank.Id] = new Dictionary<string, decimal> { ["EUR"] = -120m, ["USD"] = 10m } },
        };
        WealthBuilder.Build(input).Groups.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Class = WealthClass.Cash, ValueEur = -120m });
        WealthBuilder.Build(Input(live: new() { ["EUR"] = -0.01m })).Groups.Should().BeEmpty("bei Börsen ist das Rundung");
    }

    [Fact]
    public void Geschaetzter_Sparplan_zaehlt_mit_dem_gezahlten_Betrag()
    {
        var input = Input() with { Estimated = [new(_broker.Id, Etf.Id, 100m, new(2026, 2, 2)), new(_broker.Id, Etf.Id, 100m, new(2026, 3, 2))] };
        Only(input, WealthClass.Securities).Should().BeEquivalentTo(new
        {
            Name = "Welt-ETF", Quantity = (decimal?)null, PriceEur = (decimal?)null, ValueEur = 200m, CostEur = 200m, ValuedOn = new DateOnly(2026, 3, 2), Basis = WealthBasis.Estimated, Account = "Broker",
        });
    }

    [Fact]
    public void Depot_vom_Broker_ersetzt_die_Buchungen_und_behaelt_deren_Kaufpreis()
    {
        var day = DateOnly.FromDateTime(T0.Date);
        var input = Input(transactions: [Trade(TransactionType.Buy, 10m, 1_000m, 0, fee: 1m)], quotes: new() { [Etf.Id] = new(105m, day.AddDays(1)) }, possessions: [new() { Name = "Alt", Class = WealthClass.Cash, ValueEur = 999m, ValuedOn = day, AccountId = _broker.Id }]) with
        {
            Live = new Dictionary<Guid, IReadOnlyDictionary<string, decimal>> { [_broker.Id] = new Dictionary<string, decimal> { ["EUR"] = 50m } },
            Papers = new Dictionary<Guid, IReadOnlyList<StandingPaper>> { [_broker.Id] = [new("IE0000000001", "Anders", 10m, 110m, T0.AddDays(2), 90m), new("DE0000000002", "Neu gekauft", 2m, null, null, 7m)] },
        };

        var (groups, hints) = WealthBuilder.Build(input);

        groups.Single(g => g.Class == WealthClass.Securities).Positions.Should().BeEquivalentTo(new object[]
        {
            new { Name = "Welt-ETF", Quantity = 10m, PriceEur = 110m, ValueEur = 1_100m, CostEur = 1_001m, ValuedOn = day.AddDays(2), Basis = WealthBasis.Exchange },
            new { Name = "Neu gekauft", Quantity = 2m, PriceEur = (decimal?)null, ValueEur = (decimal?)null, CostEur = 14m, ValuedOn = (DateOnly?)null, Basis = WealthBasis.Exchange },
        });
        groups.Single(g => g.Class == WealthClass.Cash).ValueEur.Should().Be(50m, "das eingetragene Guthaben zählte sonst doppelt");
        hints.Should().BeEmpty();

        // Leer heißt verkauft, nicht unbekannt. Ein jüngerer Kurs schlägt den des Brokers.
        WealthBuilder.Build(input with { Papers = new Dictionary<Guid, IReadOnlyList<StandingPaper>> { [_broker.Id] = [] } }).Groups.Should().NotContain(g => g.Class == WealthClass.Securities);
        WealthBuilder.Build(input with { Quotes = new Dictionary<Guid, Quote> { [Etf.Id] = new(120m, day.AddDays(3)) } }).Groups.Single(g => g.Class == WealthClass.Securities).Positions[0].PriceEur.Should().Be(120m);
    }

    [Fact]
    public void Verlust_offener_Futures_mindert_das_Vermoegen_und_fehlt_ohne_Kurs()
    {
        var input = Input(live: new() { ["BTC"] = 1m }) with
        {
            OpenResults = new Dictionary<Guid, IReadOnlyDictionary<string, decimal>> { [_exchange.Id] = new Dictionary<string, decimal> { ["BTC"] = -0.1m, ["ZZZ"] = 5m } },
        };

        var group = WealthBuilder.Build(input).Groups.Should().ContainSingle().Subject;

        group.ValueEur.Should().Be(45_000m);
        group.Positions.Where(p => p.Basis == WealthBasis.OpenFutures).Select(p => p.ValueEur).Should().BeEquivalentTo(new decimal?[] { -5_000m, null });
        group.WithoutValue.Should().Equal("Offene Futures");
    }

    [Fact]
    public void Nennt_der_Stand_nicht_alle_Coins_bleiben_die_uebrigen_aus_den_Buchungen()
    {
        // Eine Wallet kennt nur ihr Netz: BTC ist dort nachweislich weg, ZZZ liegt woanders.
        var input = Input(transactions: [Coins(_exchange, Btc, 0.1m), Coins(_exchange, Zzz, 7m)], live: new() { ["BTC"] = 0m }) with
        {
            Covers = new Dictionary<Guid, IReadOnlySet<string>> { [_exchange.Id] = new HashSet<string> { "BTC" } },
        };

        Only(input, WealthClass.Crypto).Should().BeEquivalentTo(new { Symbol = "ZZZ", Quantity = 7m, Basis = WealthBasis.Bookings });
        WealthBuilder.Build(input with { Covers = new Dictionary<Guid, IReadOnlySet<string>>() }).Groups.Should().BeEmpty("eine Börse nennt ihren ganzen Bestand");
    }

    [Fact]
    public void Passt_die_Menge_nicht_zu_den_Buchungen_bleibt_der_Kaufpreis_offen() =>
        Only(Input([Lot(_exchange, Btc, 0.5m, 20_000m)], live: new() { ["BTC"] = 0.8m }), WealthClass.Crypto).CostEur.Should().BeNull();

    [Fact]
    public void Nennt_die_Bank_nur_das_Geld_bleiben_Coins_und_Depot_aus_den_Buchungen()
    {
        var cash = new Possession { Class = WealthClass.Cash, Name = "Verrechnungskonto", ValueEur = 70m, ValuedOn = new(2026, 1, 5), AccountId = _broker.Id };
        var input = Input(transactions: [Coins(_broker, Btc, 0.1m), Trade(TransactionType.Buy, 2m, 100m, 1)], possessions: [cash]) with
        {
            Live = new Dictionary<Guid, IReadOnlyDictionary<string, decimal>> { [_broker.Id] = new Dictionary<string, decimal> { ["EUR"] = 250m } },
        };

        var (groups, hints) = WealthBuilder.Build(input with { CashOnly = new HashSet<Guid> { _broker.Id } });

        hints.Should().BeEmpty();
        groups.Select(g => g.Class).Should().BeEquivalentTo([WealthClass.Crypto, WealthClass.Securities, WealthClass.Cash]);
        groups.Single(g => g.Class == WealthClass.Cash).ValueEur.Should().Be(250m, "der eingetragene Betrag desselben Kontos zählte sonst doppelt");
        WealthBuilder.Build(input).Groups.Should().NotContain(g => g.Class == WealthClass.Crypto, "eine Börse nennt ihren ganzen Bestand");
    }

    [Fact]
    public void Ohne_Boersenabruf_zaehlen_die_Buchungen_und_fehlende_Kurse_sind_nicht_null()
    {
        var group = WealthBuilder.Build(Input(transactions: [Coins(_broker, Btc, 0.1m), Coins(_broker, Zzz, 5m)])).Groups.Should().ContainSingle().Subject;

        group.ValueEur.Should().Be(5_000m);
        group.WithoutValue.Should().Equal("ZZZ");
        group.Positions[1].ValueEur.Should().BeNull();
    }

    [Fact]
    public void Ohne_laufenden_Kurs_gilt_der_letzte_bekannte_mit_seinem_Tag()
    {
        var day = new DateOnly(2026, 1, 4);
        var input = Input(transactions: [Coins(_broker, Btc, 0.1m), Coins(_broker, Zzz, 5m)], live: new() { ["ZZZ"] = 2m }) with
        {
            LastPrices = new Dictionary<string, Quote>(StringComparer.OrdinalIgnoreCase) { ["ZZZ"] = new(3m, day), ["BTC"] = new(1m, day) },
        };

        var group = WealthBuilder.Build(input).Groups.Should().ContainSingle().Subject;

        group.WithoutValue.Should().BeEmpty();
        group.ValueEur.Should().Be(5_000m + 15m + 6m, "der laufende Kurs geht vor");
        group.Positions.Where(p => p.Symbol == "ZZZ").Should().OnlyContain(p => p.PriceEur == 3m && p.ValuedOn == day);
        group.Positions.Single(p => p.Symbol == "BTC").ValuedOn.Should().BeNull();
    }

    [Fact]
    public void Verluste_mit_Futures_mindern_den_Bestand_auch_ohne_Ergebnis_der_Steuer()
    {
        // Die Lots der Steuer kennen den Verlust nicht; dann passt auch ihr Kaufpreis nicht mehr.
        var p = Only(Input([Lot(_broker, Btc, 0.5m, 20_000m)], [Coins(_broker, Btc, 0.5m), Coins(_broker, Btc, -0.2m, TransactionType.Liquidation, 3)]), WealthClass.Crypto);
        (p.Quantity, p.ValueEur, p.CostEur).Should().Be((0.3m, 15_000m, null));
        WealthBuilder.Build(Input(transactions: [Coins(_broker, Btc, -0.2m), Coins(_broker, Btc, 0.1m, day: 1)])).Groups[0].ValueEur.Should().Be(5_000m, "ein fehlender Zugang ist kein Minusbestand");
    }

    [Fact]
    public void Offener_Kauf_macht_den_Kaufpreis_unbekannt() =>
        Only(Input([Lot(_broker, Btc, 0.1m, 0m)], [Coins(_broker, Btc, 0.1m)], findings: [new ReviewFinding(FindingKind.UnknownAcquisition, "", AssetId: Btc.Id, AccountId: _broker.Id)]), WealthClass.Crypto)
            .CostEur.Should().BeNull();

    [Fact]
    public void Wertpapier_mit_Durchschnittspreis_und_letztem_gehandelten_Kurs()
    {
        var p = Only(Input(transactions: [Trade(TransactionType.Buy, 10m, 1_000m, 0, fee: 1m), Trade(TransactionType.Sell, 4m, 480m, 10)]), WealthClass.Securities);

        p.Should().BeEquivalentTo(new { Name = "Welt-ETF", Symbol = "IE0000000001", Quantity = 6m, PriceEur = 120m, ValueEur = 720m, ValuedOn = new DateOnly(2026, 1, 15), Uncertain = false });
        p.CostEur.Should().BeApproximately(600.6m, 0.0001m);
    }

    [Fact]
    public void Neuerer_eigener_Kurs_geht_vor_und_Kapitalmassnahmen_machen_unsicher()
    {
        var split = new Transaction
        {
            Type = TransactionType.Unknown, TimestampUtc = T0.AddDays(5), AccountId = _broker.Id, Source = "test", Status = TransactionStatus.NeedsReview,
            Legs = [new() { AssetId = Etf.Id, Amount = 10m, Direction = LegDirection.In }],
        };
        var p = Only(Input(transactions: [Trade(TransactionType.Buy, 10m, 1_000m, 0), split], quotes: new() { [Etf.Id] = new Quote(55m, new DateOnly(2026, 2, 1)) }), WealthClass.Securities);

        p.Should().BeEquivalentTo(new { Quantity = 20m, ValueEur = 1_100m, Uncertain = true, CostEur = (decimal?)null });
    }

    [Fact]
    public void Verkauftes_faellt_weg_und_Verkauf_ohne_Kauf_bleibt_sichtbar()
    {
        WealthBuilder.Build(Input(transactions: [Trade(TransactionType.Buy, 10m, 1_000m, 0), Trade(TransactionType.Sell, 10m, 1_100m, 1)])).Groups.Should().BeEmpty();
        Only(Input(transactions: [Trade(TransactionType.Sell, 1m, 100m, 1)]), WealthClass.Securities)
            .Should().BeEquivalentTo(new { Quantity = (decimal?)null, ValueEur = (decimal?)null, Uncertain = true });
    }

    [Fact]
    public void Eigene_Eintraege_Schulden_und_Hinweis_auf_das_Verrechnungskonto()
    {
        var day = new DateOnly(2026, 2, 1);
        Possession P(string name, WealthClass c, decimal value, Guid? account = null) => new() { Name = name, Class = c, ValueEur = value, ValuedOn = day, AccountId = account };
        var trades = new[] { Trade(TransactionType.Buy, 1m, 100m, 0) };

        var (groups, hints) = WealthBuilder.Build(Input(transactions: trades, possessions: [P("Wohnung", WealthClass.RealEstate, 200_000m), P("Kredit", WealthClass.Debt, 150_000m)]));
        groups.Sum(g => g.ValueEur).Should().Be(50_100m);
        groups[^1].ValueEur.Should().Be(-150_000m);
        hints.Should().ContainSingle().Which.Account.Should().Be("Broker");

        WealthBuilder.Build(Input(transactions: trades, possessions: [P("Guthaben", WealthClass.Cash, 10m, _broker.Id)])).CashHints.Should().BeEmpty();
    }

    [Fact]
    public void Fonds_auf_einen_Coin_folgt_dem_heutigen_Kurs_des_Coins()
    {
        var fund = new Asset { Symbol = "XBTC", Name = "CoinShares Physical Bitcoin", Class = AssetClass.Etn };
        Transaction buy = new()
        {
            Type = TransactionType.Buy, TimestampUtc = T0, AccountId = _broker.Id, Source = "test",
            Legs = [new() { AssetId = fund.Id, Amount = 10m, Direction = LegDirection.In }, new() { AssetId = Eur.Id, Amount = 800m, Direction = LegDirection.Out }],
        };
        var input = Input(transactions: [buy]);
        input = input with { Assets = new Dictionary<Guid, Asset>(input.Assets) { [fund.Id] = fund } };

        WealthBuilder.CoinQuotes(input.Transactions, input.Assets, input.Quotes).Should().Equal(new CoinQuote(fund.Id, "BTC", T0));
        // Damals 80 € je Anteil bei 100.000 € je Bitcoin, heute 50.000 €.
        Only(input with { CoinThen = new Dictionary<Guid, decimal> { [fund.Id] = 100_000m } }, WealthClass.Securities)
            .Should().BeEquivalentTo(new { PriceEur = 40m, ValueEur = 400m, ValuedOn = (DateOnly?)null, Coin = "BTC", CoinPerUnit = 0.0008m, CostEur = 800m });
        // Ohne den damaligen oder den heutigen Kurs bleibt es beim letzten Handelskurs mit Datum.
        Only(input, WealthClass.Securities).Should().BeEquivalentTo(new { PriceEur = 80m, ValuedOn = DateOnly.FromDateTime(T0.Date), Coin = (string?)null });
        Only(input with { CoinThen = new Dictionary<Guid, decimal> { [fund.Id] = 100_000m }, LivePrice = _ => null }, WealthClass.Securities).PriceEur.Should().Be(80m);
    }

    [Theory]
    [InlineData("CoinShares Physical XRP", "XRP")]
    [InlineData("21Shares Solana Staking ETP", "SOL")]
    [InlineData("WisdomTree Physical Ethereum", "ETH")]
    [InlineData("Valour Bitcoin Cash ETP", "BCH")]
    [InlineData("VanEck Bitcoin ETN", "BTC")]
    [InlineData("Bitcoin Group SE", null)]
    [InlineData("21Shares Short Bitcoin ETP", null)]
    [InlineData("21Shares 2x Long Ethereum ETP", null)]
    [InlineData("21Shares Bitcoin & Gold ETP", null)]
    [InlineData("VanEck Crypto and Blockchain Innovators", null)]
    [InlineData("CoinShares Physical Top 10 Crypto", null)]
    [InlineData("iShares MSCI World", null)]
    [InlineData(null, null)]
    public void Erkennt_nur_Produkte_auf_genau_einen_Coin(string? name, string? coin) => CoinProducts.CoinOf(name).Should().Be(coin);

    [Fact]
    public void Offene_Futures_stehen_je_Konto_mit_Sicherheit_und_Ergebnis_in_Euro()
    {
        var input = Input(live: []) with
        {
            Positions = new Dictionary<Guid, IReadOnlyList<FuturesPosition>>
            {
                [_exchange.Id] = [new("ETHZZZ", false, "ZZZ", 1m, 5m, 2m, 1m, 1m, 1m), new("BTCUSD", true, "BTC", 1m, 0.01m, 3m, 48_000m, 50_000m, -0.001m)],
            },
        };

        var account = WealthBuilder.Futures(input).Should().ContainSingle().Subject;

        account.Should().BeEquivalentTo(new { AccountId = _exchange.Id, Account = "Börse", Connected = true });
        account.Positions!.Select(p => (p.Market, p.MarginEur, p.ResultEur)).Should().Equal(("BTCUSD", 500m, -50m), ("ETHZZZ", null, null));
        WealthBuilder.Futures(input with { Positions = new Dictionary<Guid, IReadOnlyList<FuturesPosition>> { [_exchange.Id] = [] } }).Should().BeEmpty("die Börse sagt, dass nichts offen ist");
    }

    [Fact]
    public void Ohne_Angabe_der_Boerse_sind_offene_Futures_unbekannt_und_nicht_leer()
    {
        var input = Input() with { Today = DateOnly.FromDateTime(T0.Date) };
        FuturesRecord Traded(int daysAgo) => new(Guid.NewGuid(), null, T0.AddDays(-daysAgo), 2026, _exchange.Id, Btc.Id, FuturesKind.RealizedPnl, 1m, 1m, 0m, "test", null);
        WealthInput After(int daysAgo) => input with { Ledger = input.Ledger with { Futures = [Traded(daysAgo)] } };

        WealthBuilder.Futures(input).Should().BeEmpty("hier wurde nie mit Futures gehandelt");
        WealthBuilder.Futures(After(5)).Single().Should().BeEquivalentTo(new { Connected = false, Positions = (object?)null });
        WealthBuilder.Futures(After(200)).Should().BeEmpty();
    }
}
