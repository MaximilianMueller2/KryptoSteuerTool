using System.Globalization;
using KryptoSteuer.Application.Finance;
using C = KryptoSteuer.Application.Finance.PaymentCategory;

namespace KryptoSteuer.Importers.Tests.Finance;

/// <summary>Große Sammlung erfundener Zahlungen (<c>payments.tsv</c>): Jede bekommt die richtige Kategorie, und nur Verträge gelten als regelmäßig. Neue Fehlgriffe als Zeile ergänzen.</summary>
public class PaymentCollectionTests
{
    private static readonly DateOnly Today = new(2026, 12, 29);

    public sealed record Line(string Name, string Purpose, bool Card, C Category, char Kind);

    private static readonly IReadOnlyList<Line> All =
    [
        .. File.ReadLines(Path.Combine(AppContext.BaseDirectory, "Finance", "payments.tsv")).Where(l => l.Length > 0 && l[0] != '#').Select(l => l.Split('\t'))
            .Select(p => new Line(p[0], p[1], p[2] == "k", Enum.Parse<C>(p[3]), p[4][0])),
    ];

    public static IEnumerable<object[]> Names(string kinds) => All.Where(l => kinds.Contains(l.Kind)).Select(l => new object[] { l.Name, l.Purpose });

    private static Line Of(string name, string purpose) => All.First(l => l.Name == name && l.Purpose == purpose);

    private static List<(Payment, C, CategoryBasis)> Paid(Line line, IEnumerable<(DateOnly Day, decimal Amount)> list) =>
        [.. Categorizer.All([.. list.Select((x, i) => new Payment($"p{i}", Guid.Empty, x.Day, -x.Amount) { Merchant = line.Name, Purpose = line.Purpose.Length > 0 ? line.Purpose : null, Card = line.Card })], CategoryRules.Empty)];

    [Theory, MemberData(nameof(Names), "ev?")]
    public void Kategorie_stimmt(string name, string purpose)
    {
        var line = Of(name, purpose);
        Paid(line, [(Today, 20m)]).Single().Item2.Should().Be(line.Category);
    }

    /// <summary>Einkäufe mit zufälligen Tagen und Beträgen, dazwischen zweimal derselbe Betrag im Abstand eines Jahres und jeden Samstag derselbe Einkauf.</summary>
    [Theory, MemberData(nameof(Names), "e")]
    public void Einkaeufe_sind_nie_regelmaessig(string name, string purpose)
    {
        var line = Of(name, purpose);
        var random = new Random(name.Length * 31 + purpose.Length);
        List<(DateOnly, decimal)> list = [.. Enumerable.Range(0, 14).Select(_ => (Today.AddDays(-random.Next(500)), Math.Round((decimal)random.NextDouble() * 60 + 3, 2))), (Today.AddDays(-370), 24.90m), (Today.AddDays(-5), 24.90m)];
        Recurring.Find(Paid(line, list), Today).Should().BeEmpty();
        Recurring.Find(Paid(line, [(Today.AddDays(-368), 31.40m), (Today.AddDays(-3), 31.40m)]), Today).Should().BeEmpty();
        Recurring.Find(Paid(line, Enumerable.Range(0, 12).Select(i => (Today.AddDays(-7 * i), 18m + random.Next(900) / 100m))), Today).Should().BeEmpty();
    }

    [Theory, MemberData(nameof(Names), "v")]
    public void Vertraege_werden_erkannt(string name, string purpose)
    {
        var line = Of(name, purpose);
        var found = Recurring.Find(Paid(line, Enumerable.Range(0, 5).Select(i => (new DateOnly(2026, 12, 3).AddMonths(-i), 24.90m))), Today).Should().ContainSingle().Subject;
        (found.Rhythm, found.Amount, found.Category).Should().Be((Rhythm.Monthly, -24.90m, line.Category));
        Recurring.Find(Paid(line, [(new(2025, 12, 4), 240m), (new(2026, 12, 3), 240m)]), Today).Should().ContainSingle().Which.Rhythm.Should().Be(Rhythm.Yearly);
    }

    [Theory]
    [InlineData("B.ckerei Muster//M.nchen/DE", "Bäckerei Muster")]
    [InlineData("REWE Markt GmbH//Musterstadt/DE", "REWE")]
    [InlineData("St. Muster Apotheke", "St. Muster Apotheke")]
    [InlineData("Dr.Muster", "Dr.Muster")]
    [InlineData("booking.com", "booking.com")]
    public void Name_ist_lesbar(string bank, string shown) => Merchants.ShopOf(new Payment("p", Guid.Empty, Today, -1m) { Merchant = bank })!.Name.Should().Be(shown);
}
