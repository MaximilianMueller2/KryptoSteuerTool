using FluentAssertions;
using KryptoSteuer.Application.Coins;

namespace KryptoSteuer.Importers.Tests.Coins;

public class CoinProfilesTests
{
    public static TheoryData<string> Symbols => [.. CoinProfiles.All.Select(p => p.Symbol)];

    [Fact]
    public void Deckt_alte_und_neue_Coins_aus_allen_Gruppen_ab()
    {
        CoinProfiles.All.Should().HaveCountGreaterThanOrEqualTo(40);
        CoinProfiles.All.Select(p => p.Group).Distinct().Should().BeEquivalentTo(Enum.GetValues<CoinGroup>());
        CoinProfiles.All.Should().Contain(p => p.Since < 2015).And.Contain(p => p.Since >= 2024);
        CoinProfiles.All.SelectMany(p => p.Aliases.Append(p.Symbol)).Should().OnlyHaveUniqueItems();
        CoinProfiles.All.Select(p => p.Id).Should().OnlyHaveUniqueItems();
    }

    [Theory]
    [InlineData("btc", "BTC")]
    [InlineData("FTM", "S")]
    [InlineData("TON", "GRAM")]
    public void Findet_auch_fruehere_Kuerzel(string asked, string symbol) => CoinProfiles.Of(asked)!.Symbol.Should().Be(symbol);

    [Fact]
    public void Kennt_Fremdes_nicht() => CoinProfiles.Of("GIBTESNICHT").Should().BeNull();

    [Theory]
    [MemberData(nameof(Symbols))]
    public void Beantwortet_jede_Frage_kurz_und_belegt(string symbol)
    {
        var p = CoinProfiles.Of(symbol)!;
        p.Summary.Length.Should().BeInRange(30, 170);
        foreach (var text in new[] { p.What, p.Who, p.Vision, p.World, p.Now, p.Next, p.Improve }) text.Length.Should().BeInRange(40, 420, text);
        p.Strengths.Should().HaveCountGreaterThanOrEqualTo(2);
        p.Risks.Should().HaveCountGreaterThanOrEqualTo(2);
        p.Strengths.Concat(p.Risks).Should().OnlyContain(s => s.Length >= 15 && s.Length <= 170);
        p.Sources.Should().HaveCountGreaterThanOrEqualTo(2);
        p.Sources.Should().OnlyContain(s => s.Title.Length > 2 && Uri.IsWellFormedUriString(s.Url, UriKind.Absolute) && s.Url.StartsWith("https://"));
        p.AsOf.Should().BeOnOrAfter(new DateOnly(2026, 12, 1));
        p.Since.Should().BeInRange(2009, p.AsOf.Year);
    }

    [Theory]
    [MemberData(nameof(Symbols))]
    public void Begruendet_jede_Einstufung_auch_wenn_sie_offen_bleibt(string symbol)
    {
        var scores = CoinProfiles.Of(symbol)!.Scores;
        scores.Select(s => s.Aspect).Should().Equal(Enum.GetValues<CoinAspect>());
        scores.Should().OnlyContain(s => s.Why.Length >= 15 && s.Why.Length <= 200);
        scores.Should().OnlyContain(s => s.Value == null || (s.Value >= 1 && s.Value <= 5));
        // Höchstens drei offene Punkte, sonst sagt der Steckbrief zu wenig.
        scores.Count(s => s.Value is null).Should().BeLessThanOrEqualTo(3);
    }
}
