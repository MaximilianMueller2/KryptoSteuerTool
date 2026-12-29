using System.Net;
using System.Text;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Application.Secrets;
using KryptoSteuer.Importers.Tests.Bitget;
using Microsoft.Extensions.Time.Testing;

namespace KryptoSteuer.Importers.Tests.Exchanges;

/// <summary>Was die nachgestellte Börse gerade tut.</summary>
public enum Mood { Healthy, Expired, Down, NoBalance }

/// <summary>
/// Gemeinsame Prüfungen für jede Börse mit Key (docs/26-aggregation-konzept.md, Punkt 7). Geprüft wird vom Aufruf bis zur Buchung, nachgestellt ist nur die Antwort
/// im Netz. Neue Börse: ableiten und die Antworten nachstellen.
/// </summary>
public abstract class ExchangeContract
{
    protected const string Key = "mein-lese-key", Passphrase = "meine-passphrase";
    /// <summary>Erfunden; als Base64, weil Kraken das verlangt.</summary>
    protected static readonly string Secret = Convert.ToBase64String("mein-geheimes-secret"u8);
    protected static readonly DateTimeOffset Now = new(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);

    private readonly InMemoryImportStore _importStore = new();
    private readonly InMemoryExchangeSyncStore _syncStore;
    private readonly FakeTimeProvider _clock = new(Now);
    private readonly Network _network;
    private readonly IKeyConnector _connector;

    protected ExchangeContract()
    {
        _syncStore = new InMemoryExchangeSyncStore(_importStore);
        _network = new Network(this);
        _connector = Create(new Parts(_syncStore, _importStore, new ImportService([Importer], _importStore, _clock), new FakeSecretProtector(), new HttpClient(_network), _clock));
    }

    protected sealed record Parts(
        IExchangeSyncStore Store, IImportStore ImportStore, ImportService Imports, ISecretProtector Secrets, HttpClient Http, FakeTimeProvider Clock)
    {
        /// <summary>Wartezeiten vergehen im Test sofort.</summary>
        public Task Wait(TimeSpan time, CancellationToken _)
        {
            Clock.Advance(time);
            return Task.CompletedTask;
        }
    }

    protected abstract IImporter Importer { get; }

    protected abstract IKeyConnector Create(Parts parts);

    /// <summary>Antwort der gesunden Börse mit genau einer Buchung; <c>null</c> beantwortet der Prüfsatz mit 404.</summary>
    protected abstract string? Answer(HttpRequestMessage request, string body);

    /// <summary>Antwort auf einen abgelaufenen Key. Die Börse wiederholt darin den Key, wie es manche tun.</summary>
    protected abstract (HttpStatusCode Status, string Body) Expired { get; }

    protected abstract bool IsBalance(Uri uri);

    /// <summary>Fragen ohne Key, zum Beispiel nach der Uhrzeit; sie klappen auch mit einem abgelaufenen Key.</summary>
    protected virtual bool IsPublic(Uri uri) => false;

    /// <summary>Lesende Aufrufe, die trotzdem per POST gehen.</summary>
    protected virtual bool ReadsByPost(Uri uri) => false;

    protected virtual IReadOnlyDictionary<string, string> Values => new Dictionary<string, string> { ["apiKey"] = Key, ["secret"] = Secret, ["passphrase"] = Passphrase };

    private sealed class Network(ExchangeContract contract) : HttpMessageHandler
    {
        public Mood Mood { get; set; }
        public int FailNext { get; set; }
        public List<(HttpMethod Method, Uri Uri, string Body)> Calls { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            Calls.Add((request.Method, request.RequestUri!, body));
            if (Mood == Mood.Down || FailNext-- > 0 || (Mood == Mood.NoBalance && contract.IsBalance(request.RequestUri!))) return Json(HttpStatusCode.ServiceUnavailable, "<html>gestört</html>");
            if (Mood == Mood.Expired && !contract.IsPublic(request.RequestUri!)) return Json(contract.Expired.Status, contract.Expired.Body);
            return contract.Answer(request, body) is { } text ? Json(HttpStatusCode.OK, text) : Json(HttpStatusCode.NotFound, "{}");
        }

        private static HttpResponseMessage Json(HttpStatusCode status, string text) => new(status) { Content = new StringContent(text, Encoding.UTF8, "application/json") };
    }

    private Task<KeyCheck> Connect() => _connector.ConnectAsync(_importStore.AccountId, Values, CancellationToken.None);

    private Task<ExchangeSyncResult> Sync() => _connector.SyncAsync(_importStore.AccountId, CancellationToken.None);

    private void SecretFree(string? text)
    {
        foreach (var value in _connector.Fields.Select(f => Values[f.Name])) text.Should().NotContain(value);
    }

    [Fact]
    public async Task Key_wird_geprueft_und_nur_verschluesselt_gespeichert()
    {
        await Connect();

        var stored = _syncStore.Credentials[_importStore.AccountId];
        stored.Provider.Should().Be(_connector.Provider);
        foreach (var text in new[] { stored.EncryptedApiKey, stored.EncryptedSecret, stored.EncryptedPassphrase }) SecretFree(text);
    }

    [Fact]
    public async Task Fehlt_eine_Angabe_wird_nichts_gefragt_und_nichts_gespeichert()
    {
        foreach (var field in _connector.Fields)
        {
            var values = Values.ToDictionary(v => v.Key, v => v.Key == field.Name ? " " : v.Value);
            (await FluentActions.Awaiting(() => _connector.ConnectAsync(_importStore.AccountId, values, CancellationToken.None)).Should().ThrowAsync<ExchangeSyncException>())
                .Which.Message.Should().Contain(field.Label);
        }

        _network.Calls.Should().BeEmpty();
        _syncStore.Credentials.Should().BeEmpty();
    }

    [Fact]
    public async Task Zweiter_Abruf_bringt_keine_Dubletten()
    {
        await Connect();
        (await Sync()).Import.New.Should().Be(1);
        _clock.Advance(TimeSpan.FromHours(1));

        var second = await Sync();

        second.Import.New.Should().Be(0);
        _importStore.Transactions.Should().ContainSingle();
        SyncSummary.ErrorOf(_syncStore.Credentials[_importStore.AccountId].LastSyncSummary).Should().BeNull();
    }

    [Fact]
    public async Task Abgelaufener_Zugang_wird_gemeldet_ohne_Geheimnis_und_ohne_Buchung()
    {
        _network.Mood = Mood.Expired;
        SecretFree((await FluentActions.Awaiting(Connect).Should().ThrowAsync<ExchangeSyncException>()).Which.Message);
        _syncStore.Credentials.Should().BeEmpty();

        _network.Mood = Mood.Healthy;
        await Connect();
        _network.Mood = Mood.Expired;
        SecretFree((await FluentActions.Awaiting(Sync).Should().ThrowAsync<ExchangeSyncException>()).Which.Message);
        SecretFree((await FluentActions.Awaiting(() => _connector.GetStandingAsync(_importStore.AccountId, CancellationToken.None)).Should().ThrowAsync<ExchangeSyncException>()).Which.Message);

        _importStore.Transactions.Should().BeEmpty();
        _syncStore.States.Should().BeEmpty();
        var summary = SyncSummary.ErrorOf(_syncStore.Credentials[_importStore.AccountId].LastSyncSummary);
        summary.Should().NotBeNullOrEmpty();
        SecretFree(summary);
    }

    [Fact]
    public async Task Ohne_Kontostand_kommen_die_Buchungen_trotzdem_und_nichts_wird_abgeglichen()
    {
        await Connect();
        _network.Mood = Mood.NoBalance;

        var result = await Sync();

        result.Import.New.Should().Be(1);
        result.BalanceCheckSkipped.Should().NotBeNullOrEmpty();
        _syncStore.AppliedMismatches.Should().BeEmpty();
    }

    [Fact]
    public async Task Nach_einem_Ausfall_fehlt_keine_Buchung()
    {
        await Connect();
        _network.Mood = Mood.Down;
        await FluentActions.Awaiting(Sync).Should().ThrowAsync<ExchangeSyncException>();
        _syncStore.States.Should().BeEmpty();

        _network.Mood = Mood.Healthy;
        (await Sync()).Import.New.Should().Be(1);
    }

    [Fact]
    public async Task Eine_kurze_Stoerung_faellt_nicht_auf()
    {
        await Connect();
        _network.FailNext = 1;

        var result = await Sync();

        result.Import.New.Should().Be(1);
        result.FailedSections.Should().BeEmpty();
    }

    [Fact]
    public async Task Liest_nur_und_schickt_nie_ein_Geheimnis_mit()
    {
        await Connect();
        await Sync();
        await _connector.GetStandingAsync(_importStore.AccountId, CancellationToken.None);

        _network.Calls.Should().OnlyContain(c => c.Method == HttpMethod.Get || (c.Method == HttpMethod.Post && ReadsByPost(c.Uri)));
        foreach (var call in _network.Calls)
        {
            SecretFree(Uri.UnescapeDataString(call.Uri.ToString()));
            SecretFree(call.Body);
        }
    }

    [Fact]
    public void Beschreibt_seine_Felder_und_was_er_liefert()
    {
        _connector.Fields.Select(f => f.Name).Should().OnlyHaveUniqueItems().And.BeSubsetOf(["apiKey", "secret", "passphrase"]);
        _connector.Fields.Should().Contain(f => f.Secret).And.OnlyContain(f => f.Label.Length > 0);
        _connector.Traits.Should().Be(ConnectorTraits.Exchange);
    }
}
