using System.Text.Json;
using KryptoSteuer.Application.Ai;
using KryptoSteuer.Application.Finance;
using C = KryptoSteuer.Application.Finance.PaymentCategory;

namespace KryptoSteuer.Importers.Tests.Finance;

/// <summary>Welche Ladennamen an eine KI gehen dürfen und was mit ihrer Antwort geschieht; alle Namen sind erfunden.</summary>
public class ShopSortingTests
{
    private static readonly DateOnly Day = new(2026, 12, 1);
    private int _ids;

    private Payment Paid(string name, decimal amount = -12) => new($"c{_ids++}", Guid.Empty, Day, amount) { Merchant = name, Card = true };
    private Payment Bank(string name, decimal amount = -12, string? purpose = null) => new($"b{_ids++}", Guid.Empty, Day, amount) { Merchant = name, Purpose = purpose };
    private static IReadOnlyList<string> NamesOf(CategoryRules rules, params Payment[] payments) => [.. ShopSorting.Unknown(Categorizer.All(payments, rules), rules).Select(s => s.Name)];
    private static AiReply Reply(string json) => new(json, "m", new(1, 1, 0), 0.01m, [], []);

    [Fact]
    public void Nur_unbekannte_Unternehmen_gehen_hinaus_nie_Menschen_Betraege_oder_Nummern() =>
        NamesOf(CategoryRules.Empty,
            Paid("Zwirbelix Quendorf"), Paid("Zwirbelix Quendorf"), Bank("Quastelwerk GmbH", purpose: "Rechnung 4711 für Erika Muster"),
            Paid("Blubbix 0815 AB12345678"),
            // Ein Mensch, ein Geldeingang, ein bekannter Laden und ein Zahlungsdienst bleiben hier.
            Bank("Erika Muster"), Paid("Ploppix", 20), Paid("REWE Markt 12"), Paid("PayPal"),
            // Hinter diesen Namen kann ein Mensch oder etwas Vertrauliches stehen.
            Paid("Dr. Max Muster"), Paid("Praxis am Quendor"), Paid("Gemeinschaftspraxis Quendor"), Paid("MVZ Quendor"), Paid("Kanzlei Quendor"), Paid("info@quendor.example"))
        .Should().Equal("Blubbix", "Quastelwerk GmbH", "Zwirbelix Quendorf");

    [Fact]
    public void Jeder_Laden_wird_nur_einmal_gefragt_auch_wenn_die_KI_ihn_nicht_kannte()
    {
        var (known, unknown) = (Paid("Zwirbelix Quendorf"), Paid("Quastelwerk"));
        var names = ShopSorting.Unknown(Categorizer.All([known, unknown], CategoryRules.Empty), CategoryRules.Empty);
        var sorted = ShopSorting.Read(Reply("""{"items":[{"n":2,"c":"Leisure"}]}"""), names);
        sorted.Should().BeEquivalentTo(new Dictionary<string, C> { [names[0].Key] = C.Unknown, [names[1].Key] = C.Leisure });

        var rules = CategoryRules.Empty with { Sorted = sorted };
        NamesOf(rules, known, unknown).Should().BeEmpty();
        Categorizer.Of(known, rules).Should().Be((C.Leisure, CategoryBasis.Ai));
        Categorizer.Of(unknown, rules).Should().Be((C.Unknown, CategoryBasis.None));
    }

    [Fact]
    public void Eigene_Angaben_und_feste_Regeln_gehen_der_KI_vor()
    {
        var (own, coded) = (Paid("Zwirbelix Quendorf"), Paid("Quastelwerk") with { Code = "5411" });
        var rules = new CategoryRules(new Dictionary<string, C> { [Merchants.ShopOf(own)!.Key] = C.Pets }, new Dictionary<string, C>())
        {
            Sorted = new Dictionary<string, C> { [Merchants.ShopOf(own)!.Key] = C.Leisure, [Merchants.ShopOf(coded)!.Key] = C.Leisure },
        };
        Categorizer.Of(own, rules).Category.Should().Be(C.Pets);
        Categorizer.Of(coded, rules).Category.Should().Be(C.Groceries);
    }

    [Fact]
    public void Unbrauchbares_in_der_Antwort_zaehlt_nicht()
    {
        Shop[] names = [new("A", "A"), new("B", "B"), new("C", "C")];
        ShopSorting.Read(Reply("""{"items":[{"n":0,"c":"Leisure"},{"n":1,"c":"Income"},{"n":2,"c":"Quatsch"},{"n":3,"c":"Pets"},{"n":3,"c":"Travel"},{"n":9,"c":"Pets"}]}"""), names)
            .Should().BeEquivalentTo(new Dictionary<string, C> { ["A"] = C.Unknown, ["B"] = C.Unknown, ["C"] = C.Pets });
        var broken = () => ShopSorting.Read(Reply("{}"), names);
        broken.Should().Throw<AiException>().Which.CostUsd.Should().Be(0.01m);
    }

    [Fact]
    public void Der_Text_nennt_jeden_Laden_einmal_und_nichts_ueber_den_Menschen()
    {
        var text = ShopSorting.Write([new("ZWIRBELIX", "Zwirbelix"), new("QUASTELWERK", "Quastelwerk")]);
        text.Should().Be("1 Zwirbelix\n2 Quastelwerk");
        using var schema = JsonDocument.Parse(ShopSorting.Schema);
        var offered = schema.RootElement.GetProperty("properties").GetProperty("items").GetProperty("items").GetProperty("properties").GetProperty("c").GetProperty("enum").EnumerateArray().Select(e => e.GetString()).ToList();
        offered.Should().NotContain(["Income", "Moved", "Saving", "Unknown", "Other", "Cash"]);
        offered.Should().OnlyContain(c => ShopSorting.Instructions.Contains($"\n{c}: "));
    }
}
