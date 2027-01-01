using System.Globalization;
using FluentAssertions;
using KryptoSteuer.Application.Tax;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Model;

namespace KryptoSteuer.Importers.Tests.Tax;

/// <summary>Spur eines Coins: Was zählt mit, was nicht, und woher kann der fehlende Rest kommen?</summary>
public class CoinTrailTests
{
    private static readonly Asset Xrp = new() { Symbol = "XRP", Class = AssetClass.Crypto };
    private static readonly Asset Eur = new() { Symbol = "EUR", Class = AssetClass.Fiat };
    private static readonly Account Bitget = new() { Name = "Bitget", Type = AccountType.Exchange, Platform = "Bitget" };
    private static readonly Account Wallet = new() { Name = "Ledger", Type = AccountType.Wallet, Platform = "Wallet" };

    private static DateTimeOffset T(string s) => DateTimeOffset.Parse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);

    private static Transaction Tx(string at, TransactionType type, decimal xrp, decimal eur = 0, Account? account = null, TransactionStatus status = TransactionStatus.Ok)
    {
        var legs = new List<TransactionLeg>();
        if (xrp != 0) legs.Add(new() { AssetId = Xrp.Id, Direction = xrp > 0 ? LegDirection.In : LegDirection.Out, Amount = Math.Abs(xrp) });
        if (eur != 0) legs.Add(new() { AssetId = Eur.Id, Direction = eur > 0 ? LegDirection.In : LegDirection.Out, Amount = Math.Abs(eur) });
        return new()
        {
            Type = type, TimestampUtc = T(at), AccountId = (account ?? Bitget).Id, Source = "test", ExternalId = at, Status = status, Legs = legs, RawRecordIds = [Guid.NewGuid()],
        };
    }

    private static CoinTrail Trail(
        Transaction sale, IEnumerable<Transaction> before, IReadOnlyList<SourceRow>? rows = null, IReadOnlyList<OpeningBalance>? openings = null, IReadOnlyList<ReviewDecision>? decisions = null)
    {
        var data = new TaxData([.. before, sale], [Xrp, Eur], [], decisions ?? [], openings);
        var result = data.Run(new TaxRunRequest { Year = 2026 }, null).Result;
        return CoinTrailBuilder.Build(sale, Xrp.Id, data, result, rows ?? [], new[] { Bitget, Wallet }.ToDictionary(a => a.Id));
    }

    private static readonly Transaction Buy = Tx("2024-06-01T10:00:00Z", TransactionType.Buy, 200, -100);
    private static Transaction Sale(decimal quantity) => Tx("2024-11-19T10:00:00Z", TransactionType.Sell, -quantity, quantity);

    [Fact]
    public void Einzahlung_ohne_Absender_wird_als_passende_Herkunft_genannt()
    {
        var deposit = Tx("2024-10-05T10:00:00Z", TransactionType.Deposit, 250);
        var trail = Trail(Sale(450), [Buy, deposit]);

        trail.Should().BeEquivalentTo(new { Symbol = "XRP", Account = "Bitget", Needed = 450m, Known = 200m, Missing = 250m });
        var clue = trail.Clues.Should().ContainSingle().Subject;
        clue.Should().BeEquivalentTo(new { Kind = TrailClueKind.Deposit, Quantity = 250m, Fits = true });
        clue.Text.Should().Contain("05.10.2024").And.Contain("250 XRP");
        trail.Entries.Select(e => (e.What, e.Change, e.Known, e.State)).Should().Equal(
            ("Kauf", 200, 200, TrailState.Counted), ("Einzahlung", 250, 200, TrailState.Open), ("Verkauf", -450, 200, TrailState.Open));
    }

    [Fact]
    public void Nur_bestaetigte_Buchung_faellt_auf_auch_wenn_die_Datei_den_Bestand_kennt()
    {
        var odd = Tx("2024-10-05T10:00:00Z", TransactionType.Unknown, 250, status: TransactionStatus.NeedsReview);
        var sale = Sale(450);
        SourceRow Row(Transaction t, string type, decimal change, decimal balance) => new(t.RawRecordIds[0], "XRP", type, change, balance);
        var trail = Trail(sale, [Buy, odd], [Row(Buy, "Buy", 200, 200), Row(odd, "Convert", 250, 450), Row(sale, "Sell", -450, 0)],
            decisions: [new ReviewDecision { TransactionId = odd.Id, Kind = ReviewDecisionKind.Acknowledged, CreatedAtUtc = T("2026-01-01T00:00:00Z") }]);

        trail.SourceBefore.Should().Be(450, "die Datei belegt, dass die Coins da waren");
        trail.Clues.Should().ContainSingle().Which.Text.Should().Contain("„Convert“").And.Contain("als geprüft bestätigt");
        trail.Entries[1].Should().BeEquivalentTo(new { AtSource = (decimal?)450m, Known = 200m, State = TrailState.Reviewed });
    }

    [Theory]
    [InlineData(false, TrailState.Reviewed, 200, 1)]
    [InlineData(true, TrailState.Counted, 450, 0)]
    public void Bestaetigte_Buchung_steht_einmal_da_und_zaehlt_erst_mit_Kaufpreis(bool priced, TrailState state, int known, int clues)
    {
        var odd = Tx("2024-10-05T10:00:00Z", TransactionType.Unknown, 250, status: TransactionStatus.NeedsReview);
        var trail = Trail(Sale(450), [Buy, odd],
            openings: [new OpeningBalance(Bitget.Id, Xrp.Id, 250, odd.TimestampUtc, priced ? new OpeningPurchase(null, 100) : null, OpeningOrigin.ReviewedBooking)],
            decisions: [new ReviewDecision { TransactionId = odd.Id, Kind = ReviewDecisionKind.Acknowledged, CreatedAtUtc = T("2026-01-01T00:00:00Z") }]);

        trail.Entries.Should().HaveCount(3);
        trail.Entries[1].State.Should().Be(state);
        trail.Known.Should().Be(known);
        trail.Clues.Should().HaveCount(clues);
    }

    [Fact]
    public void Offener_Zugang_und_interne_Umbuchung_stehen_in_der_Spur()
    {
        var transfer = Tx("2024-10-05T10:00:00Z", TransactionType.Unknown, 0, status: TransactionStatus.Ignored);
        var trail = Trail(Sale(450), [Buy, transfer], [new SourceRow(transfer.RawRecordIds[0], "XRP", "Transfer in", 250, 450)],
            [new OpeningBalance(Bitget.Id, Xrp.Id, 250, transfer.TimestampUtc, null, OpeningOrigin.OtherArea)]);

        trail.Entries.Select(e => (e.What, e.State)).Should().Equal(("Kauf", TrailState.Counted), ("Zugang aus anderem Bereich", TrailState.Open),
            ("Umbuchung „Transfer in“", TrailState.Internal), ("Verkauf", TrailState.Open));
        trail.Clues.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Kind = TrailClueKind.Inflow, Fits = true });
    }

    [Fact]
    public void Andere_Konten_liefern_Hinweise_ohne_etwas_zu_behaupten()
    {
        var trail = Trail(Sale(450), [
            Buy, Tx("2024-06-02T10:00:00Z", TransactionType.Buy, 900, -500, Wallet), Tx("2024-10-01T10:00:00Z", TransactionType.Withdrawal, -251, account: Wallet)]);

        trail.Clues.Select(c => (c.Kind, c.Fits)).Should().Equal((TrailClueKind.OtherAccountOut, true), (TrailClueKind.OtherAccountHeld, false));
        trail.Clues[0].Text.Should().Contain("von Ledger ab");
        trail.Clues[1].Quantity.Should().Be(649);
    }

    [Fact]
    public void Bestand_vor_dem_Export_heisst_auch_so()
    {
        var trail = Trail(Sale(450), [Buy], openings: [new OpeningBalance(Bitget.Id, Xrp.Id, 250, Buy.TimestampUtc, null)]);
        var clue = trail.Clues.Should().ContainSingle().Subject;
        clue.Kind.Should().Be(TrailClueKind.BeforeExport);
        clue.Text.Should().Contain("Der Kauf war davor");
    }

    [Fact]
    public void Ohne_Spur_bleibt_die_Liste_leer()
    {
        var trail = Trail(Sale(450), [Buy]);
        trail.Clues.Should().BeEmpty();
        trail.Missing.Should().Be(250);
        trail.SourceBefore.Should().BeNull();
    }

    private sealed class Reader(params CoinOpening[] openings) : IOpeningBalanceReader
    {
        public string Source => "test";
        public string ExternalIdPrefix => "";
        public IReadOnlyList<CoinOpening> Read(IReadOnlyCollection<RawRecord> records, IReadOnlyList<CoinMove> moves) => openings;
        public IReadOnlyList<SourceRow> Rows(IEnumerable<RawRecord> records) => [];
    }

    [Theory]
    [InlineData(200, 250)] // 200 sind durch eine ältere Quelle belegt, 250 bleiben offen
    [InlineData(450, 0)]
    public void Aeltere_Buchungen_erklaeren_nur_was_sie_wirklich_belegen(int bought, int open)
    {
        var older = Tx("2024-06-01T10:00:00Z", TransactionType.Buy, bought, -100);
        var first = Sale(450);
        var record = new RawRecord
        {
            Id = first.RawRecordIds[0], Source = "test", ExternalId = "1", Payload = "", FileHash = "", ContentHash = "", ImportRunId = Guid.NewGuid(), ImportedAtUtc = first.TimestampUtc,
        };
        var built = OpeningBalances.Build([new Reader(new CoinOpening(record.Id, "XRP", 450))], [new AccountRawRecord(Bitget.Id, record)], [older, first],
            new[] { Xrp, Eur }.ToDictionary(a => a.Id), []);
        built.Sum(o => o.Quantity).Should().Be(open);
    }
}
