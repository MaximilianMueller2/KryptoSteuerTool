using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Market;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>„Geldanlage verstehen“: Geschichte für alle gleich, ohne eigene Daten. Alle Reihen sind erfunden.</summary>
public sealed class KnowledgeEndpointTests : IAsyncLifetime
{
    private const string Url = "/api/market/knowledge";
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    public Task InitializeAsync() => _postgres.StartAsync();
    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    [Fact]
    public async Task Erst_mit_langer_Geschichte_gibt_es_eine_Antwort()
    {
        await using var app = new ApiFactory(_postgres.GetConnectionString(), migrate: true);
        using var client = app.CreateClient();
        (await client.GetAsync(Url)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var end = DateOnly.FromDateTime(DateTime.UtcNow);
        var month = new DateOnly(end.Year, end.Month, 1);
        SeriesPoint[] Points(decimal level, int step, bool monthEnd = true) => [.. Enumerable.Range(0, 300).Select(i => new SeriesPoint(monthEnd ? month.AddMonths(i - 298).AddDays(-1) : month.AddMonths(i - 299), level + i % step))];
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var series = scope.ServiceProvider.GetRequiredService<IMarketSeriesStore>();
            foreach (var fund in new[] { "ivv-total", "iev-total", "ewj-total" }) await series.SaveAsync(fund, Points(100m, 3), CancellationToken.None);
            await series.SaveAsync(MarketIds.UsdPerEur, Points(1m, 1), CancellationToken.None);
            (await client.GetAsync(Url)).StatusCode.Should().Be(HttpStatusCode.NoContent, "ohne Zinsen und Gold ist die Geschichte nicht vollständig");
            foreach (var rate in new[] { StoryIds.LongRate, StoryIds.ShortRate }) await series.SaveAsync(StoryIds.Oecd(rate, "deu"), Points(2m, 1, false), CancellationToken.None);
            await series.SaveAsync(FactorIds.WorldBank("gold"), Points(1_000m, 2, false), CancellationToken.None);
        }

        var view = await client.GetFromJsonAsync<JsonElement>(Url);
        view.GetProperty("world").GetProperty("months").GetInt32().Should().BeGreaterThan(240);
        var mixes = view.GetProperty("mixes").GetProperty("mixes");
        mixes.GetArrayLength().Should().Be(5);
        mixes[4].GetProperty("path").GetArrayLength().Should().BeGreaterThan(240);
    }
}
