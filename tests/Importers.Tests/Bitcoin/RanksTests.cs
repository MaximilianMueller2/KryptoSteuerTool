using FluentAssertions;
using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Importers.Tests.Bitcoin;

/// <summary>Die Prognose sortiert nicht mehr alles, sondern sucht nur die gebrauchten Plätze; heraus kommen muss genau dasselbe.</summary>
public class RanksTests
{
    private static float[] Values(int count, int seed, Func<Random, double> next)
    {
        var random = new Random(seed);
        return [.. Enumerable.Range(0, count).Select(_ => (float)next(random))];
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(25)]
    [InlineData(300)]
    [InlineData(3000)]
    public void An_den_gesuchten_Plaetzen_steht_derselbe_Wert_wie_nach_dem_Sortieren(int count)
    {
        float[][] cases =
        [
            Values(count, 1, r => r.NextDouble() - 0.5), Values(count, 2, r => r.Next(4)), Values(count, 3, _ => 7),
            [.. Enumerable.Range(0, count).Select(i => (float)i)], [.. Enumerable.Range(0, count).Select(i => (float)-i)], [.. Enumerable.Range(0, count).Select(i => (float)Math.Abs(i - count / 2))],
        ];
        int[] ranks = [.. new[] { 0.1, 0.25, 0.5, 0.75, 0.9 }.Select(q => (int)Math.Round((count - 1) * q))];
        foreach (var values in cases)
        {
            float[] sorted = [.. values.Order()];
            var found = values.ToArray();
            Ranks.Place(found.AsSpan(), ranks);
            ranks.Select(r => found[r]).Should().Equal(ranks.Select(r => sorted[r]));
            found.Order().Should().Equal(sorted, "kein Wert darf verloren gehen");
        }
    }

    [Fact]
    public void Je_Tag_ueber_alle_Verlaeufe_kommt_dasselbe_heraus_wie_einzeln_sortiert()
    {
        float[][] paths = [.. Enumerable.Range(0, 301).Select(run => Values(70, run, r => r.NextDouble()))];
        int[] days = [.. Enumerable.Range(0, 40), 45, 60, 69];
        int[] ranks = [30, 150, 270];
        var expected = days.Select(d => paths.Select(p => p[d]).Order().ToArray()).Select(c => ranks.Select(r => c[r]).ToArray()).ToArray();
        foreach (var parallel in new[] { false, true }) Ranks.PerDay(paths, days, ranks, parallel).Should().BeEquivalentTo(expected, o => o.WithStrictOrdering());
    }
}
