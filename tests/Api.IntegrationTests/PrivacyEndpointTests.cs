using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KryptoSteuer.Api.Security;
using KryptoSteuer.Application.Secrets;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Tests.TaxReturns.Wages;
using KryptoSteuer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Auskunft, Export, Widerruf und Löschung sowie der Schutz vor fremden Webseiten. Alle Personen, Konten und Beträge sind erfunden.</summary>
public sealed class PrivacyEndpointTests : IAsyncLifetime
{
    private const string Invented = "muster-muster-muster", Address = "bc1qmusteradresse";
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private ApiFactory _factory = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        _factory = new ApiFactory(_postgres.GetConnectionString(), migrate: true);
        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    private async Task<T> Db<T>(Func<AppDbContext, ISecretProtector, Task<T>> work)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<AppDbContext>(), scope.ServiceProvider.GetRequiredService<ISecretProtector>());
    }

    private async Task<Guid> Fill()
    {
        var created = await _client.PostAsJsonAsync("/api/accounts", new { name = "Musterbörse", type = "Exchange", platform = "Musterbörse" });
        created.EnsureSuccessStatusCode();
        var account = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var profile = await _client.PostAsJsonAsync("/api/tax-profiles", new { kind = "Person", data = new { firstName = "Alex", lastName = "Muster", state = "BY", maritalStatus = "single" } });
        var profileId = (await profile.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var taxReturn = await _client.PostAsJsonAsync("/api/tax-returns", new { profileId, year = 2025 });
        using var form = new MultipartFormDataContent { { new ByteArrayContent(WagePdf.Build(WagePdf.Datev("März 2025", WagePdf.Usual, WagePdf.Usual))), "files", "maerz.pdf" } };
        (await _client.PostAsync($"/api/tax-returns/{(await taxReturn.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid()}/wage-documents", form)).EnsureSuccessStatusCode();

        await Db(async (db, secrets) =>
        {
            var now = DateTimeOffset.UtcNow;
            ExchangeCredential Credential(string provider, string rest) => new()
            {
                AccountId = account, Provider = provider, CreatedAtUtc = now, EncryptedApiKey = secrets.Protect(Invented), EncryptedSecret = secrets.Protect(Invented), EncryptedPassphrase = secrets.Protect(rest),
            };
            db.ExchangeCredentials.AddRange(Credential("bitget", Invented), Credential("wallet", $"{{\"Addresses\":[\"{Address}\"]}}"));
            db.ServiceSecrets.Add(new() { Name = "anthropic", EncryptedValue = secrets.Protect(Invented), UpdatedAtUtc = now });
            db.BankMovements.Add(new() { AccountId = account, Key = "1", BookedOn = new(2026, 3, 2), Amount = -12.34m, Currency = "EUR", EncryptedDetails = secrets.Protect("""{"Name":"Bäckerei Beispiel"}"""), CreatedAtUtc = now });
            db.BankFetches.Add(new() { Key = "zaehler", AtUtc = now });
            db.ImportRuns.Add(new() { Source = "generic-csv", FileName = "../Mein Export.csv", FileHash = "a", Content = "Zeit;Art"u8.ToArray(), AccountId = account, CreatedAtUtc = now, ReportJson = """{"new":1}""" });
            db.MarketSeries.AddRange(new MarketSeriesPoint { Series = "eur-day:ZZZ", Day = new(2026, 3, 2), Value = 2 }, new MarketSeriesPoint { Series = "ecb-usd", Day = new(2026, 3, 2), Value = 1.1m });
            return await db.SaveChangesAsync();
        });
        return account;
    }

    private async Task<Dictionary<string, string>> Export()
    {
        var response = await _client.GetAsync("/api/privacy/export");
        response.EnsureSuccessStatusCode();
        response.Content.Headers.ContentDisposition!.FileNameStar.Should().StartWith("Benouly-Daten-").And.EndWith(".zip");
        using var zip = new ZipArchive(new MemoryStream(await response.Content.ReadAsByteArrayAsync()));
        return zip.Entries.ToDictionary(e => e.FullName, e => new StreamReader(e.Open()).ReadToEnd());
    }

    [Fact]
    public async Task Jede_Tabelle_ist_eingeordnet()
    {
        var known = PersonalTables.Own.Keys.Concat(PersonalTables.Kept).ToHashSet();
        await Db((db, _) =>
        {
            db.Model.GetEntityTypes().Select(e => e.ClrType).Should().BeEquivalentTo(known, "sonst fehlt eine Tabelle in Auskunft und Löschung");
            return Task.FromResult(0);
        });
        // Alles, was unter „Gespeichert“ steht, gehört auch wirklich zu dieser Gruppe.
        foreach (var (group, (counted, _)) in PersonalTables.Shown) counted.Should().OnlyContain(t => PersonalTables.Own[t] == group);
    }

    [Fact]
    public async Task Auskunft_und_Export_zeigen_alles_ausser_Schluesseln()
    {
        await Fill();
        var text = await _client.GetStringAsync("/api/privacy");
        text.Should().NotContain(Invented).And.NotContain(Address);
        var view = JsonDocument.Parse(text).RootElement;
        int Count(string group) => view.GetProperty("stored").EnumerateArray().Single(g => g.GetProperty("group").GetString() == group).GetProperty("count").GetInt32();
        (Count("Accounts"), Count("Bank"), Count("Tax"), Count("Access"), Count("Files")).Should().Be((1, 1, 3, 3, 1));
        view.GetProperty("accesses").EnumerateArray().Select(a => a.GetProperty("provider").GetString()).Should().BeEquivalentTo("bitget", "wallet");
        view.GetProperty("services").EnumerateArray().Select(a => a.GetString()).Should().Equal("anthropic");

        var files = await Export();
        files.Values.Should().NotContain(v => v.Contains(Invented));
        files["daten/TaxProfiles.json"].Should().Contain("Muster");
        files["daten/BankMovements.json"].Should().Contain("Bäckerei Beispiel").And.Contain("-12.34");
        files["daten/ExchangeCredentials.json"].Should().Contain(Address);
        files.Single(f => f.Key.StartsWith("dateien/")).Should().Match<KeyValuePair<string, string>>(f => f.Key.EndsWith("-Mein_Export.csv") && f.Value == "Zeit;Art");
        files.Single(f => f.Key.StartsWith("lohnbelege/")).Value.Should().StartWith("%PDF");
        files.Where(f => f.Key.StartsWith("daten/")).Should().OnlyContain(f => JsonDocument.Parse(f.Value, default).RootElement.ValueKind == JsonValueKind.Array);
    }

    [Fact]
    public async Task Widerruf_loescht_Zugaenge_und_laesst_Buchungen()
    {
        await Fill();
        var view = await (await _client.PostAsync("/api/privacy/revoke", null)).Content.ReadFromJsonAsync<JsonElement>();
        view.GetProperty("accesses").GetArrayLength().Should().Be(0);
        view.GetProperty("services").GetArrayLength().Should().Be(0);
        (await Db((db, _) => db.ExchangeCredentials.CountAsync())).Should().Be(0);
        (await Db((db, _) => db.BankMovements.CountAsync())).Should().Be(1);
    }

    [Fact]
    public async Task Loeschen_braucht_die_Bestaetigung_und_laesst_nur_Marktdaten_und_die_Bankgrenze()
    {
        await Fill();
        (await _client.PostAsJsonAsync("/api/privacy/erase", new { confirmation = "ja" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Db((db, _) => db.Accounts.CountAsync())).Should().Be(1);

        (await _client.PostAsJsonAsync("/api/privacy/erase", new { confirmation = "LÖSCHEN" })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var files = await Export();
        files.Where(f => f.Key.StartsWith("daten/")).Should().OnlyContain(f => f.Value.Trim() == "[]");
        (await Db((db, _) => db.BankFetches.CountAsync())).Should().Be(1, "die Grenze der Bank gilt weiter");
        (await Db((db, _) => db.MarketSeries.Select(s => s.Series).ToListAsync())).Should().Equal("ecb-usd");

        // Danach lässt sich wieder von vorn anfangen.
        (await _client.PostAsJsonAsync("/api/accounts", new { name = "Neu", type = "Exchange", platform = "Musterbörse" })).EnsureSuccessStatusCode();
        (await _client.GetFromJsonAsync<JsonElement>("/api/overview")).GetProperty("accounts").GetInt32().Should().Be(1);
    }

    [Fact]
    public async Task Fremde_Webseiten_duerfen_nichts_aendern_und_Antworten_bleiben_nicht_liegen()
    {
        async Task<HttpResponseMessage> Send(HttpMethod method, Action<HttpRequestMessage> change)
        {
            var request = new HttpRequestMessage(method, "/api/privacy" + (method == HttpMethod.Post ? "/revoke" : ""));
            change(request);
            return await _client.SendAsync(request);
        }

        (await Send(HttpMethod.Post, r => r.Headers.Add("Sec-Fetch-Site", "cross-site"))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Post, r => r.Headers.Add("Origin", "https://fremd.example"))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Post, r => r.Headers.Add("Sec-Fetch-Site", "same-origin"))).StatusCode.Should().Be(HttpStatusCode.OK);
        // Ein umgelenkter Name zeigt zwar auf diesen Rechner, nennt sich aber anders.
        (await Send(HttpMethod.Get, r => r.Headers.Host = "fremd.example")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Send(HttpMethod.Get, _ => { })).Headers.CacheControl!.NoStore.Should().BeTrue();
    }

    [Theory]
    [InlineData("same-origin", null, false)]
    [InlineData("none", null, false)]
    [InlineData("same-site", null, true)]
    [InlineData("cross-site", "http://localhost:4200", true)]
    [InlineData(null, null, false)]
    [InlineData(null, "http://localhost:4200", false)]
    [InlineData(null, "https://localhost.fremd.example", true)]
    [InlineData(null, "null", true)]
    public void Fremde_Herkunft_wird_erkannt(string? site, string? origin, bool foreign) => OwnBrowserOnly.IsForeign(site, origin, "localhost").Should().Be(foreign);
}
