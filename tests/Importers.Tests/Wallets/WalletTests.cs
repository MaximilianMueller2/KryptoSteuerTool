using System.Net;
using System.Text.Json;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Tests.Bitget;
using KryptoSteuer.Importers.Wallets;
using Microsoft.Extensions.Time.Testing;

namespace KryptoSteuer.Importers.Tests.Wallets;

/// <summary>Alle Adressen stammen aus veröffentlichten Beispielen (BIP 84, BIP 173, Vitalik Buterin, Solana-Doku), nie von einer eigenen Wallet.</summary>
public class WalletTests
{
    /// <summary>Kontoschlüssel und erste Adressen aus dem Beispiel in BIP 84.</summary>
    private const string Zpub = "zpub6rFR7y4Q2AijBEqTUquhVz398htDFrtymD9xYYfG1m4wAcvPhXNfE3EfH1r1ADqtfSdVCToUG868RvUUkgDKf31mGDtKsAYz2oz2AGutZYs";
    private const string First = "bc1qcr8te4kr609gcawutmrza0j4xv80jy8z306fyu", Second = "bc1qnjg0jd8228aq7egyzacy8cys3knf9xvrerkf9g", Change = "bc1q8c6fshw2dlwun7ekn9qwf37cu2rn755upcp6el";
    private const string Eth = "0xd8dA6BF26964aF9D7eEd9e03E53415D37aA96045", Sol = "9WzDXwBbmkg8ZTbNMqUxvQRAyrZzDsGYdLVL9zYtAWWM";
    private const string Usdc = "0xA0b86991c6218b36c1d19D4a2e9Eb0cE3606eB48";

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero));
    private readonly InMemoryImportStore _imports = new();
    private readonly InMemoryExchangeSyncStore _store;
    private readonly Chain _chain = new();
    private readonly WalletSyncService _service;

    public WalletTests()
    {
        _store = new(_imports);
        _service = new(_store, _imports, new FakeSecretProtector(), new WalletReader(new HttpClient(_chain), _clock) { Pause = TimeSpan.Zero }, _clock);
    }

    /// <summary>Nachgestellte Dienste. Bitcoin: Guthaben und Zahl der Bewegungen je Adresse.</summary>
    private sealed class Chain : HttpMessageHandler
    {
        public Dictionary<string, (long Sats, int Count)> Bitcoin { get; } = [];
        public Dictionary<string, string> Tokens { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<string> Asked { get; } = [];
        public HashSet<string> Down { get; } = [];
        public bool NoStakes { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!;
            Asked.Add(url.ToString());
            if (Down.Contains(url.Host)) return new(HttpStatusCode.TooManyRequests);
            if (request.Method == HttpMethod.Get)
            {
                var (sats, count) = Bitcoin.GetValueOrDefault(url.Segments[^1]);
                return Json($$$"""{"chain_stats":{"funded_txo_sum":{{{sats + 500}}},"spent_txo_sum":500,"tx_count":{{{count}}}},"mempool_stats":{"funded_txo_sum":0,"spent_txo_sum":0,"tx_count":0}}""");
            }

            var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken)).RootElement;
            if (body.ValueKind == JsonValueKind.Array)
                return Json("[" + string.Join(",", body.EnumerateArray().Reverse().Select(c => $$$"""{"id":{{{c.GetProperty("id")}}},"result":"{{{(c.GetProperty("method").GetString() == "eth_getBalance" ? "0x14d1120d7b160000" : Tokens.GetValueOrDefault(c.GetProperty("params")[0].GetProperty("to").GetString()!, "0x0"))}}}"}""")) + "]");
            string Token(string mint, string amount, int decimals) => JsonSerializer.Serialize(new { account = new { data = new { parsed = new { info = new { mint, tokenAmount = new { amount, decimals } } } } } });
            return body.GetProperty("method").GetString() switch
            {
                "getBalance" => Json("""{"result":{"value":2500000000}}"""),
                "getTokenAccountsByOwner" when body.GetProperty("params")[1].GetProperty("programId").GetString() == WalletTokens.SolanaPrograms[0] =>
                    Json($$$"""{"result":{"value":[{{{Token("EPjFWdd5AufqSSqeM2qN1xzybapC8G4wEGGkZwyTDt1v", "12500000", 6)}}},{{{Token("Werbung", "999", 2)}}},{{{Token("Bild", "1", 0)}}},{{{Token("Leer", "0", 6)}}}]}}"""),
                "getTokenAccountsByOwner" => Json("""{"result":{"value":[]}}"""),
                _ => NoStakes ? Json("""{"error":{"code":1}}""") : Json("""{"result":[{"account":{"lamports":1000000000}}]}"""),
            };
        }

        private static HttpResponseMessage Json(string text) => new(HttpStatusCode.OK) { Content = new StringContent(text, System.Text.Encoding.UTF8, "application/json") };
    }

    private async Task<ExchangeStanding> SaveAsync(params string[] addresses)
    {
        await _service.SaveAsync(_imports.AccountId, await _service.CheckAsync(_imports.AccountId, addresses, default), default);
        return await _service.GetStandingAsync(_imports.AccountId, default);
    }

    [Theory]
    [InlineData("1A1zP1eP5QGefi2DMPTfTL5SLmv7DivfNa", WalletNetwork.Bitcoin)]
    [InlineData(" bc1qar0srrr7xfkvy5l643lydnw9re59gtzzwf5mdq ", WalletNetwork.Bitcoin)]
    [InlineData(Eth, WalletNetwork.Ethereum)]
    [InlineData(Sol, WalletNetwork.Solana)]
    public void Erkennt_das_Netz(string text, WalletNetwork network) => WalletAddress.Parse(text).Should().Be(new WalletAddress(network, text.Trim()));

    [Theory]
    [InlineData("abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon about", "Seed-Phrase")]
    [InlineData("5HueCGU8rMjxEXxiPuD5BDku4MkFqeZyd4dZ1jvhTVqvbTLvyTJ", "privaten Schlüssel")]
    [InlineData("0x0000000000000000000000000000000000000000000000000000000000000001", "privaten Schlüssel")]
    [InlineData("xprv9s21ZrQH143K3QTDL4LXw2F7HEK3wJUD2nW2nRk4stbPy6cq3jPPqjiChkVvvNKmPGJxWUtg6LnF5kejMRNNU3TGtRBeJgk33yuGBxrMPHi", "privaten Schlüssel")]
    [InlineData("bc1qar0srrr7xfkvy5l643lydnw9re59gtzzwf5mdz", "erkennt die App nicht")]
    [InlineData("", "erkennt die App nicht")]
    public async Task Geheimes_und_Vertipptes_wird_abgewiesen_ohne_es_zu_wiederholen_oder_zu_senden(string text, string reason)
    {
        var error = (await FluentActions.Awaiting(() => _service.CheckAsync(_imports.AccountId, [text], default)).Should().ThrowAsync<ExchangeSyncException>()).Which.Message;
        error.Should().Contain(reason);
        if (text.Length > 0) error.Should().NotContain(text);
        _chain.Asked.Should().BeEmpty();
    }

    [Fact]
    public async Task Kontoschluessel_findet_alle_Adressen_auch_Wechselgeld_und_verlaesst_den_Rechner_nie()
    {
        (_chain.Bitcoin[First], _chain.Bitcoin[Second], _chain.Bitcoin[Change]) = ((0, 2), (150_000_000, 1), (25_000_000, 1));
        (await SaveAsync(Zpub)).Balances["BTC"].Should().Be(1.75m);
        _chain.Asked.Should().NotContain(a => a.Contains("pub"));
        _store.Identifiers[_imports.AccountId].Should().Be(First, "im Report steht eine Adresse, nie der Schlüssel zum ganzen Konto");
        var full = _chain.Asked.Count;
        full.Should().Be(22 + 21, "nach der letzten benutzten Adresse folgen zwanzig leere");

        // Der nächste Abruf fragt nur, was Guthaben hat, und wenige neue.
        _chain.Asked.Clear();
        _clock.Advance(TimeSpan.FromMinutes(30));
        await _service.SyncAsync(_imports.AccountId, default);
        _chain.Asked.Should().HaveCount(1 + 5 + 1 + 5);

        // Eine längst leere Adresse bekommt wieder Geld: Das fällt spätestens nach einem Tag auf.
        _chain.Bitcoin[First] = (10_000_000, 3);
        _clock.Advance(TimeSpan.FromDays(1));
        await _service.SyncAsync(_imports.AccountId, default);
        (await _service.GetBalancesAsync(_imports.AccountId, default))["BTC"].Should().Be(1.85m);
    }

    [Fact]
    public async Task Ethereum_zaehlt_nur_Token_mit_bekanntem_Vertrag_und_verkraftet_riesige_Mengen()
    {
        _chain.Tokens[Usdc] = "0x5f5e100";
        // 10 Billionen SHIB mit 18 Nachkommastellen passen nicht als ganze Zahl in decimal.
        _chain.Tokens["0x95aD61b0a150d79219dCF64E1E6Cc01f0B64C4cE"] = "0x" + (System.Numerics.BigInteger.Pow(10, 31)).ToString("x");
        var standing = await SaveAsync(Eth);
        standing.Balances.Should().BeEquivalentTo(new Dictionary<string, decimal> { ["ETH"] = 1.5m, ["USDC"] = 100m, ["SHIB"] = 10_000_000_000_000m });
        standing.Covers.Should().BeEquivalentTo(["ETH", "USDC", "SHIB"]);
    }

    [Fact]
    public async Task Solana_zaehlt_Gestaktes_mit_und_nennt_unbekannte_Token()
    {
        (await SaveAsync(Sol)).Balances.Should().BeEquivalentTo(new Dictionary<string, decimal> { ["SOL"] = 3.5m, ["USDC"] = 12.5m });
        (await _service.StatusAsync(_imports.AccountId, default)).Addresses.Single().Should().BeEquivalentTo(new { Unknown = 1, Warning = (string?)null });

        _chain.NoStakes = true;
        await _service.SyncAsync(_imports.AccountId, default);
        (await _service.StatusAsync(_imports.AccountId, default)).Addresses.Single().Warning.Should().Contain("Gestaktes SOL");
    }

    [Fact]
    public async Task Stoerung_wechselt_den_Dienst_und_behaelt_sonst_den_letzten_Stand()
    {
        _chain.Bitcoin[First] = (100_000_000, 1);
        _chain.Down.Add("mempool.space");
        (await SaveAsync(First)).Balances["BTC"].Should().Be(1m);
        var at = _clock.GetUtcNow();

        _chain.Down.Add("blockstream.info");
        _clock.Advance(TimeSpan.FromHours(1));
        await FluentActions.Awaiting(() => _service.SyncAsync(_imports.AccountId, default)).Should().ThrowAsync<ExchangeSyncException>();
        var status = await _service.StatusAsync(_imports.AccountId, default);
        (status.StandingAtUtc, status.LastSyncAtUtc).Should().Be((at, _clock.GetUtcNow()));
        status.Error.Should().Contain("nicht erreichbar");
        (await _service.GetBalancesAsync(_imports.AccountId, default))["BTC"].Should().Be(1m);
    }

    [Fact]
    public async Task Dieselbe_Adresse_zaehlt_nie_doppelt()
    {
        var first = await _service.CheckAsync(_imports.AccountId, [Eth, Eth.ToLowerInvariant()], default);
        first.Should().ContainSingle();
        // Dasselbe in einem anderen Konto: Die Kette kennt die Adresse nur einmal.
        await _service.SaveAsync(Guid.NewGuid(), first, default);
        await FluentActions.Awaiting(() => _service.CheckAsync(_imports.AccountId, [Eth], default)).Should().ThrowAsync<ExchangeSyncException>().WithMessage("*doppelt*");
    }
}
