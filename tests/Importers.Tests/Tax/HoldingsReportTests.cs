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
        return HoldingsReport.Build(result, new[] { Sol, Eth, Eur }.ToDictionary(a => a.Id), new Dictionary<Guid, string> { [Account] = "Kraken" }, Today);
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
    public void Kennzeichnet_einen_Bestand_mit_offenen_Punkten()
    {
        // Ohne Kurs lässt sich der Tausch nicht rechnen: Beide Coins warten, ihre Mengen sind noch nicht endgültig.
        var holdings = Build(
            Tx("2024-05-02T10:00:00Z", TransactionType.Buy, (Sol, 20), (Eur, -2600)),
            Tx("2025-02-01T10:00:00Z", TransactionType.Trade, (Sol, -15), (Eth, 1)));

        holdings.Single(h => h.Asset == "SOL").Open.Should().BeTrue();
    }
}
