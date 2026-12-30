using System.Globalization;
using FluentAssertions;
using KryptoSteuer.Application.Reports;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Pricing;

namespace KryptoSteuer.Importers.Tests.Tax;

/// <summary>Summen je Börse und Coin, wie die Anbieter sie ab 2026 melden (KStTG), und gekennzeichnete Vorgänge.</summary>
public class ReportedTotalsTests
{
    private static readonly Asset Btc = new() { Symbol = "BTC", Class = AssetClass.Crypto };
    private static readonly Asset Eth = new() { Symbol = "ETH", Class = AssetClass.Crypto };
    private static readonly Asset Eur = new() { Symbol = "EUR", Class = AssetClass.Fiat };
    private static readonly Account Exchange = new() { Name = "Musterbörse", Type = AccountType.Exchange, Platform = "Bitvavo" };
    private static readonly Account Wallet = new() { Name = "Ledger", Type = AccountType.Wallet, Platform = "Wallet" };
    private static readonly Dictionary<Guid, Asset> Assets = new[] { Btc, Eth, Eur }.ToDictionary(a => a.Id);

    private static DateTimeOffset T(string s) => DateTimeOffset.Parse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);

    private static Transaction Tx(string at, TransactionType type, Account account, params (Asset Asset, decimal Change, bool Fee)[] legs) => new()
    {
        Type = type, TimestampUtc = T(at), AccountId = account.Id, Source = "test", ExternalId = at,
        Legs = legs.Select(l => new TransactionLeg { AssetId = l.Asset.Id, Direction = l.Change > 0 ? LegDirection.In : LegDirection.Out, Amount = Math.Abs(l.Change), IsFee = l.Fee }).ToList(),
    };

    private static IReadOnlyList<ReportedRow> Build(IPriceBook prices, params Transaction[] list) =>
        ReportedTotals.Build(2026, list, Assets, prices, [Exchange, Wallet]);

    private static readonly InMemoryPriceBook Prices = new InMemoryPriceBook()
        .Add(Btc.Id, T("2026-03-01T00:00:00Z"), 50_000m, "Test", TimeSpan.FromDays(300))
        .Add(Eth.Id, T("2026-03-01T00:00:00Z"), 2_000m, "Test", TimeSpan.FromDays(300));

    [Fact]
    public void Kaeufe_und_Verkaeufe_gegen_Euro_zaehlen_ohne_Gebuehr_mit_Menge_und_Anzahl()
    {
        var rows = Build(Prices,
            Tx("2026-04-01T10:00:00Z", TransactionType.Buy, Exchange, (Btc, 0.1m, false), (Eur, -5_000m, false), (Eur, -10m, true)),
            Tx("2026-05-01T10:00:00Z", TransactionType.Buy, Exchange, (Btc, 0.2m, false), (Eur, -9_000m, false)),
            Tx("2026-06-01T10:00:00Z", TransactionType.Sell, Exchange, (Btc, -0.05m, false), (Eur, 2_600m, false)));

        rows.Select(r => (r.Account, r.Asset, r.Kind, r.Count, r.Quantity, r.ValueEur)).Should().Equal(
            ("Musterbörse", "BTC", ReportedKind.BoughtForFiat, 2, 0.3m, 14_000m),
            ("Musterbörse", "BTC", ReportedKind.SoldForFiat, 1, 0.05m, 2_600m));
    }

    [Fact]
    public void Ein_Tausch_steht_bei_beiden_Coins_mit_dem_Marktwert()
    {
        var rows = Build(Prices, Tx("2026-04-01T10:00:00Z", TransactionType.Trade, Exchange, (Eth, 2.5m, false), (Btc, -0.1m, false)));

        rows.Select(r => (r.Asset, r.Kind, r.Count, r.Quantity, r.ValueEur)).Should().Equal(
            ("BTC", ReportedKind.GivenInSwap, 1, 0.1m, 5_000m), ("ETH", ReportedKind.ReceivedInSwap, 1, 2.5m, 5_000m));
    }

    [Fact]
    public void Uebertragungen_stehen_getrennt_nach_Art()
    {
        var rows = Build(Prices,
            Tx("2026-04-01T10:00:00Z", TransactionType.Deposit, Exchange, (Btc, 0.1m, false)),
            Tx("2026-04-02T10:00:00Z", TransactionType.Staking, Exchange, (Btc, 0.02m, false)),
            Tx("2026-04-02T11:00:00Z", TransactionType.Airdrop, Exchange, (Btc, 0.01m, false)),
            Tx("2026-04-03T10:00:00Z", TransactionType.Withdrawal, Exchange, (Btc, -0.03m, false), (Btc, -0.001m, true)),
            Tx("2026-04-04T10:00:00Z", TransactionType.Spend, Exchange, (Btc, -0.01m, false)));

        rows.Select(r => (r.Kind, r.Count, r.Quantity, r.ValueEur)).Should().Equal(
            (ReportedKind.TransferredIn, 1, 0.1m, 5_000m), (ReportedKind.RewardIn, 1, 0.02m, 1_000m), (ReportedKind.AirdropIn, 1, 0.01m, 500m), (ReportedKind.TransferredOut, 2, 0.04m, 2_000m));
    }

    [Fact]
    public void Fehlt_ein_Kurs_bleibt_die_Summe_unbekannt_und_ist_nie_null_Euro()
    {
        var row = Build(new InMemoryPriceBook(), Tx("2026-04-01T10:00:00Z", TransactionType.Deposit, Exchange, (Btc, 0.1m, false))).Should().ContainSingle().Subject;
        row.ValueEur.Should().BeNull();
        row.Quantity.Should().Be(0.1m);
    }

    [Fact]
    public void Eigene_Wallets_andere_Jahre_Futures_und_Ungeklaertes_zaehlen_nicht()
    {
        var unclear = Tx("2026-04-01T10:00:00Z", TransactionType.Deposit, Exchange, (Btc, 1m, false));
        unclear.Status = TransactionStatus.Ignored;
        Build(Prices, unclear,
            Tx("2026-04-01T10:00:00Z", TransactionType.Deposit, Wallet, (Btc, 0.1m, false)),
            Tx("2025-12-31T22:00:00Z", TransactionType.Deposit, Exchange, (Btc, 0.1m, false)),
            Tx("2026-04-01T10:00:00Z", TransactionType.FuturesPnL, Exchange, (Btc, 0.1m, false)),
            Tx("2026-04-01T10:00:00Z", TransactionType.Deposit, Exchange, (Eur, 100m, false))).Should().BeEmpty();
    }

    [Fact]
    public void Das_Meldejahr_beginnt_um_Mitternacht_in_Berlin() =>
        Build(Prices, Tx("2025-12-31T23:30:00Z", TransactionType.Deposit, Exchange, (Btc, 0.1m, false))).Should().ContainSingle();

    [Fact]
    public void Airdrops_Hard_Forks_DeFi_und_Umstellungen_sind_gekennzeichnet()
    {
        Transaction With(Transaction t, string note) { t.Note = note; return t; }
        var rows = SpecialEvents.Build(2026,
            [
                Tx("2026-02-01T10:00:00Z", TransactionType.Airdrop, Exchange, (Btc, 0.1m, false)),
                With(Tx("2026-02-02T10:00:00Z", TransactionType.Airdrop, Wallet, (Eth, 1m, false)), "Hard Fork"),
                With(Tx("2026-02-03T10:00:00Z", TransactionType.Trade, Wallet, (Eth, 1m, false), (Btc, -0.04m, false)), "DeFi: Liquidität eingezahlt"),
                With(Tx("2026-02-04T10:00:00Z", TransactionType.Trade, Exchange, (Eth, 1m, false), (Btc, -0.04m, false)), "Token-Umstellung BTC → ETH"),
                Tx("2026-02-05T10:00:00Z", TransactionType.Buy, Exchange, (Btc, 0.1m, false), (Eur, -5_000m, false)),
                Tx("2025-02-05T10:00:00Z", TransactionType.Airdrop, Exchange, (Btc, 0.1m, false)),
            ], Assets, id => id == Wallet.Id ? "Ledger" : "Musterbörse", airdropsAreIncome: false);

        rows.Select(r => (r.Label, r.Account, r.Assets)).Should().Equal(
            ("Airdrop", "Musterbörse", "+0,1 BTC"), ("Hard Fork", "Ledger", "+1 ETH"),
            ("DeFi", "Ledger", "+1 ETH, −0,04 BTC"), ("Umstellung oder Wrapping", "Musterbörse", "+1 ETH, −0,04 BTC"));
        rows[0].Treatment.Should().Contain("Anschaffungskosten 0 EUR");
        rows[1].Treatment.Should().Contain("nicht aufgeteilt");
        rows[3].Treatment.Should().Contain("Veräußerung");
    }

    [Fact]
    public void Mit_Gegenleistung_gilt_ein_Airdrop_als_Einkunft() =>
        SpecialEvents.Build(2026, [Tx("2026-02-01T10:00:00Z", TransactionType.Airdrop, Exchange, (Btc, 0.1m, false))], Assets, _ => "x", airdropsAreIncome: true)
            .Single().Treatment.Should().Contain("Marktwert").And.NotContain("0 EUR");
}
