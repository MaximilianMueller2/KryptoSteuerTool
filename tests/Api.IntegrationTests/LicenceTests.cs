using System.Net;
using System.Net.Http.Json;
using KryptoSteuer.Api.Bitcoin;
using KryptoSteuer.Api.Market;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Licensing;
using KryptoSteuer.Application.Market;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace KryptoSteuer.Api.IntegrationTests;

public sealed class LicencePolicyTests
{
    [Fact]
    public void Privat_geht_alles_oeffentlich_nur_Erlaubtes()
    {
        LicencePolicy Of(string use, string? granted = null) => LicencePolicy.Parse(use, granted);
        DataLicence L(string id) => DataLicences.All.Single(l => l.Id == id);

        DataLicences.All.Should().OnlyContain(l => LicencePolicy.Own.Allows(l));
        foreach (var id in new[] { "ishares", "okx", "coingecko", "binance", "bitvavo", "fredcsv", "gpr" }) Of("Public").Allows(L(id)).Should().BeFalse(id);
        foreach (var id in new[] { "bitview", "worldbank", "eia", "coinmetrics" }) Of("public").Allows(L(id)).Should().BeTrue(id);
        Of("Commercial").Allows(L("coinmetrics")).Should().BeFalse("CC BY-NC");
        Of("Commercial", "okx; CoinGecko").Allows(L("coingecko")).Should().BeTrue("dafür gibt es dann einen eigenen Tarif");
        Of("Public").AllowsFred("VIXCLS").Should().BeFalse("der VIX gehört Cboe");
        Of("Public").AllowsFred("CPIAUCSL").Should().BeTrue();
    }

    [Theory]
    [InlineData("öffentlich", null)]
    [InlineData("7", null)]
    [InlineData("Public", "okxx")]
    public void Ein_Tippfehler_gilt_nie_als_Erlaubnis(string use, string? granted) =>
        ((Action)(() => LicencePolicy.Parse(use, granted))).Should().Throw<InvalidOperationException>();

    [Fact]
    public void Jede_Quelle_ist_eingetragen_und_begruendet()
    {
        DataLicences.All.Select(l => l.Id).Should().OnlyHaveUniqueItems();
        DataLicences.All.Should().OnlyContain(l => l.Reason.Length > 10 && l.Data.Length > 5);
        DataLicences.All.Where(l => l.Basis != LicenceBasis.Open).Should().OnlyContain(l => l.Terms != null, "was gelesen wurde, lässt sich nachlesen");
        ((Action)(() => DataLicences.Of(new("https://neue-quelle.example")))).Should().Throw<InvalidOperationException>();
    }
}

/// <summary>Braucht einen laufenden Docker-Daemon (Testcontainers).</summary>
public sealed class LicenceGateTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private ApiFactory _factory = null!;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        _factory = new ApiFactory(_postgres.GetConnectionString(), migrate: true);
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    /// <summary>Antwortet immer; erreicht ihn eine gesperrte Quelle, hat die Sperre versagt.</summary>
    private sealed class Web : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") });
    }

    private static readonly string[] Names = [.. BitcoinSourceExtensions.ClientNames, .. MarketSourceExtensions.ClientNames, "x", "telegram",
        .. new[] { "Bitvavo", "Bitget", "Binance", "Bybit", "Okx" }.SelectMany(n => new[] { "live-" + n, "candles-" + n }), "live-BybitEu"];

    [Fact]
    public async Task Oeffentlich_kommt_keine_gesperrte_Quelle_durch_und_der_Bitcoin_Kurs_bleibt()
    {
        await using var app = _factory.WithWebHostBuilder(b => b.UseSetting("Licences:Use", "Public").ConfigureServices(s =>
        {
            foreach (var name in Names) s.AddHttpClient(name).ConfigurePrimaryHttpMessageHandler(() => new Web());
        }));
        var clients = app.Services.GetRequiredService<IHttpClientFactory>();
        foreach (var name in Names)
        {
            using var client = clients.CreateClient(name);
            var licence = name == "telegram" ? DataLicences.Of(new("https://t.me")) : DataLicences.Of(client.BaseAddress!);
            var call = () => client.GetAsync("/");
            if (licence.Public == Permission.Yes) await call.Should().NotThrowAsync(name);
            else (await call.Should().ThrowAsync<LicenceException>(name)).Which.Message.Should().Contain(licence.Name);
        }

        using var scope = app.Services.CreateScope();
        scope.ServiceProvider.GetServices<IMarketSeriesSource>().Should().Contain(s => s.Series == MarketSeries.History);
        SourceErrors.Of(new LicenceException(DataLicences.All[0])).Should().Contain("nicht öffentlich");
    }

    [Fact]
    public async Task Gewerblich_kommt_der_Bitcoin_Verlauf_von_Bitview()
    {
        await using var app = _factory.WithWebHostBuilder(b => b.UseSetting("Licences:Use", "Commercial"));
        using var scope = app.Services.CreateScope();
        scope.ServiceProvider.GetServices<IMarketSeriesSource>().Single(s => s.Series == MarketSeries.History).Provider.Should().Contain("Bitview");
    }

    private sealed record Row(string Id, string Name, string Public, bool Shown);
    private sealed record View(string Use, Row[] Sources);

    [Fact]
    public async Task Vorgabe_ist_privat_und_die_Uebersicht_nennt_jede_Quelle()
    {
        var view = (await _factory.CreateClient().GetFromJsonAsync<View>("/api/licences"))!;
        view.Use.Should().Be("Private");
        view.Sources.Should().HaveCount(DataLicences.All.Count).And.OnlyContain(s => s.Shown);
        view.Sources.Single(s => s.Id == "ishares").Public.Should().Be("No");
    }

    [Fact]
    public async Task Mit_eigenen_Konten_startet_keine_oeffentliche_Fassung()
    {
        (await _factory.CreateClient().PostAsJsonAsync("/api/accounts", new { name = "Testkonto", type = "Exchange", platform = "Bitget", country = "SC" })).EnsureSuccessStatusCode();
        using var app = _factory.WithWebHostBuilder(b => b.UseSetting("Licences:Use", "Public"));
        ((Action)(() => app.CreateClient())).Should().Throw<InvalidOperationException>().WithMessage("*eigene Konten*");
    }
}
