using System.Globalization;
using FluentAssertions;
using KryptoSteuer.Application.Tax;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Model;

namespace KryptoSteuer.Importers.Tests.Tax;

/// <summary>Bestand heute: was davon steuerfrei wäre und ob die Menge wegen offener Punkte noch nicht stimmt.</summary>
public class HoldingsReportTests
{
    private static readonly Asset Sol = new() { Symbol = "SOL", Class = AssetClass.Crypto };
    private static readonly Asset Eth = new() { Symbol = "ETH", Class = AssetClass.Crypto };
    private static readonly Asset Eur = new() { Symbol = "EUR", Class = AssetClass.Fiat };
    private static readonly Guid Account = Guid.NewGuid();
    private static readonly DateOnly Today = new(2025, 12, 1);

    private static Transaction Tx(string at, TransactionType type, params (Asset Asset, decimal Amount)[] legs) => new()
    {
        Type = type, TimestampUtc = DateTimeOffset.Parse(at, CultureInfo.InvariantCulture), AccountId = Account, Source = "test", ExternalId = at, Status = TransactionStatus.Ok,
        RawRecordIds = [Guid.NewGuid()],
        Legs = legs.Select(l => new TransactionLeg { AssetId = l.Asset.Id, Direction = l.Amount > 0 ? LegDirection.In : LegDirection.Out, Amount = Math.Abs(l.Amount) }).ToList(),
    };

    private static IReadOnlyList<HoldingView> Build(params Transaction[] transactions)
    {
        var result = new TaxData(transactions, [Sol, Eth, Eur], [], [], null).Run(new TaxRunRequest { Year = 2025 }, null).Result;
        return HoldingsReport.Build(result, new[] { Sol, Eth, Eur }.ToDictionary(a => a.Id), new Dictionary<Guid, string> { [Account] = "Kraken" }, transactions, Today);
    }

    [Fact]
    public void Zeigt_welcher_Teil_schon_steuerfrei_ist_und_ab_wann_alles()
    {
        var sol = Build(
            Tx("2024-05-02T10:00:00Z", TransactionType.Buy, (Sol, 3), (Eur, -300)),
            Tx("2025-06-10T10:00:00Z", TransactionType.Buy, (Sol, 1), (Eur, -150))).Single();

        sol.Should().BeEquivalentTo(new { Quantity = 4m, TaxFreeQuantity = 3m, AllTaxFreeFrom = new DateOnly(2026, 6, 11), Open = false });
    }

    [Fact]
    public void Ein_Transfer_ueber_Silvester_ist_im_alten_Jahr_kein_offener_Punkt()
    {
        var (from, to) = (Guid.NewGuid(), Guid.NewGuid());
        Transaction At(Guid account, string at, TransactionType type, params (Asset Asset, decimal Amount)[] legs)
        {
            var t = Tx(at, type, legs);
            return new Transaction { Type = t.Type, TimestampUtc = t.TimestampUtc, AccountId = account, Source = t.Source, ExternalId = t.ExternalId, Status = t.Status, RawRecordIds = t.RawRecordIds, Legs = t.Legs };
        }

        var data = new TaxData(
        [
            At(from, "2025-05-02T10:00:00Z", TransactionType.Buy, (Sol, 3), (Eur, -300)),
            At(from, "2025-12-31T21:30:00Z", TransactionType.Withdrawal, (Sol, -3)),
            At(to, "2025-12-31T23:30:00Z", TransactionType.Deposit, (Sol, 3)), // in Berlin schon der 1. Januar
            At(to, "2026-01-01T12:00:00Z", TransactionType.Deposit, (Eth, 1)),
        ], [Sol, Eth, Eur], [], [], null);
        var run = data.Run(new TaxRunRequest { Year = 2025 }, 2025);

        run.Result.Findings.Should().BeEmpty();
        run.Result.Holdings[(to, Sol.Id)].Should().Be(3);
        run.Input.Transactions.Should().HaveCount(2, "die Buchungen des neuen Jahres gehören nicht in den Bericht des alten");
        data.Run(new TaxRunRequest { Year = 2026 }, 2026).Result.Findings.Should().ContainSingle().Which.AssetId.Should().Be(Eth.Id);
    }

    [Fact]
    public void Kennzeichnet_einen_Bestand_mit_offenen_Punkten()
    {
        // Ohne Kurs lässt sich der Tausch nicht rechnen: Beide Coins warten, ihre Mengen sind noch nicht endgültig.
        var holdings = Build(
            Tx("2024-05-02T10:00:00Z", TransactionType.Buy, (Sol, 20), (Eur, -2600)),
            Tx("2025-02-01T10:00:00Z", TransactionType.Trade, (Sol, -15), (Eth, 1)));

        holdings.Single(h => h.Asset == "SOL").Open.Should().BeTrue();
        holdings.Single(h => h.Asset == "SOL").Gap.Should().Be(new HoldingGap(FindingKind.MissingPrice, 2025, "ETH"), "geklärt wird es beim anderen Coin des Tauschs, und dorthin führt der Hinweis");
    }
}
