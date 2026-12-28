using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Equities;

namespace KryptoSteuer.Importers.Tests.Equities;

public sealed class EquityDirectoryTests
{
    private static readonly DateOnly Day = new(2026, 12, 24);

    private static FundHolding H(string ticker, string name, decimal weight, string sector = "Information Technology", string location = "United States", decimal? price = 100) => new(ticker, name, sector, location, weight, price);

    private static readonly IReadOnlyList<EquityRef> All = EquityDirectory.Build(
    [
        new("acwi", Day, [H("NVDA", "NVIDIA CORP", 5), H("GOOGL", "ALPHABET INC CLASS A", 2), H("GOOG", "ALPHABET INC CLASS C", 1.5m), H("SAP", "SAP", 0.3m, location: "Germany"), H("MUV2", "MUENCHENER RUECKVERSICHERUNGS-GESE", 0.1m, "Financials", "Germany")]),
        new("ivv", Day, [H("NVDA", "NVIDIA CORP", 8), H("GOOGL", "ALPHABET INC CLASS A", 3), H("SAP", "SAPIENS INC", 0.01m)]),
        new("iwm", Day, [H("TINY", "TINY CORP", 0.2m), H("X", "LEER", 0)]),
    ]);

    [Fact]
    public void Jede_Aktie_steht_einmal_da_mit_US_Kuerzel_und_Weltanteil()
    {
        All.Select(e => (e.Id, e.Weight)).Should().StartWith([("nvidia", 5), ("alphabet", 3.5)]);
        var alphabet = All.Single(e => e.Id == "alphabet");
        (alphabet.Ticker, alphabet.American, alphabet.Sector).Should().Be(("GOOGL", true, "Technologie"));
        All.Single(e => e.Id == "sap-deutschland").American.Should().BeFalse();
        All.Single(e => e.Id == "tiny").Weight.Should().BeNull("im Weltindex steht sie nicht");
        All.Should().OnlyHaveUniqueItems(e => e.Id).And.NotContain(e => e.Id == "leer");
    }

    [Fact]
    public void Suche_findet_Kuerzel_vor_Namen()
    {
        EquityDirectory.Search(All, "sap", 9).Select(e => e.Id).Should().Equal("sap-deutschland", "sapiens");
        EquityDirectory.Search(All, " Alph", 9).Single().Id.Should().Be("alphabet");
        EquityDirectory.Search(All, "n'vidia", 9).Should().ContainSingle("Apostrophe stehen in den Fondsdateien nicht");
        EquityDirectory.Search(All, "", 2).Should().HaveCount(2);
        EquityDirectory.Search(All, "gibt es nicht", 9).Should().BeEmpty();
    }

    [Fact]
    public void Tageskurse_je_Aktie_ohne_leere_Zeilen()
    {
        var closes = EquityDirectory.ClosesOf(new("acwi", Day, [H("GOOG", "ALPHABET INC CLASS C", 1, price: 90), H("GOOGL", "ALPHABET INC CLASS A", 2, price: 91), H("A", "OHNE KURS", 1, price: null)]));
        closes.Should().Equal(new Dictionary<string, decimal> { ["alphabet"] = 91 });
    }
}
