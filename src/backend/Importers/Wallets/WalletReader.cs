using System.Globalization;
using System.Net.Http.Json;
using System.Numerics;
using System.Text.Json;
using NBitcoin;

namespace KryptoSteuer.Importers.Wallets;

/// <summary>Was über die Adressen eines Bitcoin-Kontos schon bekannt ist, damit nicht jeder Abruf von vorn sucht.</summary>
/// <param name="Next">Je Kette die erste noch nie benutzte Adresse.</param>
/// <param name="Held">Je Kette die Adressen mit Guthaben.</param>
public sealed record KeyScan(ScriptPubKeyType Type, DateTimeOffset FullAtUtc, int[] Next, int[][] Held);

/// <param name="Unknown">Token, die nicht auf der Liste der App stehen; sie zählen nicht mit.</param>
/// <param name="Warning">Was diesmal fehlt.</param>
public sealed record WalletReading(Dictionary<string, decimal> Balances, int Unknown = 0, string? Warning = null, KeyScan? Scan = null);

/// <summary>
/// Liest den Stand öffentlicher Adressen aus der Blockchain, ohne Anmeldung und nur lesend. Der jeweilige Dienst sieht Adresse und IP; ein Kontoschlüssel (xpub) verlässt den Rechner nie, nur die daraus berechneten Adressen.
/// Token zählen nur mit bekannter Vertragsadresse, weil jeder eine Fälschung mit gleichem Namen verschicken kann.
/// </summary>
public sealed class WalletReader(HttpClient http, TimeProvider clock)
{
    private static readonly string[] BitcoinHosts = ["https://mempool.space/api", "https://blockstream.info/api"];
    private const string EthereumUrl = "https://ethereum-rpc.publicnode.com", SolanaUrl = "https://api.mainnet-beta.solana.com";
    private const int Gap = 20, QuickGap = 5, MaxAddresses = 1000;
    /// <summary>Eine alte Adresse kann wieder Geld bekommen; einmal am Tag zählen deshalb alle.</summary>
    private static readonly TimeSpan FullEvery = TimeSpan.FromDays(1);

    /// <summary>Abstand zwischen zwei Fragen an denselben Dienst.</summary>
    public TimeSpan Pause { get; init; } = TimeSpan.FromMilliseconds(120);

    private int _host;

    public static string CoinOf(WalletNetwork network) => network switch { WalletNetwork.Bitcoin => "BTC", WalletNetwork.Ethereum => "ETH", _ => "SOL" };

    public Task<WalletReading> ReadAsync(WalletAddress address, KeyScan? known, CancellationToken cancellationToken) => address.Network switch
    {
        WalletNetwork.Ethereum => EthereumAsync(address.Text, cancellationToken),
        WalletNetwork.Solana => SolanaAsync(address.Text, cancellationToken),
        _ when address.IsKey => KeyAsync(address, known, cancellationToken),
        _ => SingleAsync(address.Text, cancellationToken),
    };

    // --- Bitcoin ---

    private async Task<WalletReading> SingleAsync(string address, CancellationToken cancellationToken) => new(new() { ["BTC"] = (await BitcoinAsync(address, cancellationToken)).Amount });

    private async Task<WalletReading> KeyAsync(WalletAddress key, KeyScan? known, CancellationToken cancellationToken)
    {
        var type = known?.Type ?? key.KeyType() ?? await TypeAsync(key, cancellationToken);
        var full = known is null || clock.GetUtcNow() - known.FullAtUtc >= FullEvery;
        var (next, held, sum) = (new int[2], new int[2][], 0m);
        for (var chain = 0; chain < 2; chain++)
        {
            var with = new List<int>();
            async Task<bool> Used(int index)
            {
                var (amount, used) = await BitcoinAsync(key.Derive(type, chain, index), cancellationToken);
                if (amount != 0) with.Add(index);
                sum += amount;
                return used;
            }

            var start = full ? 0 : known!.Next[chain];
            next[chain] = start;
            if (!full) foreach (var index in known!.Held[chain]) await Used(index);
            for (var index = start; index < MaxAddresses && index - next[chain] < (full ? Gap : QuickGap); index++)
                if (await Used(index)) next[chain] = index + 1;
            held[chain] = [.. with];
        }

        return new(new() { ["BTC"] = sum }, Scan: new(type, full ? clock.GetUtcNow() : known!.FullAtUtc, next, held));
    }

    /// <summary>Ein „xpub“ nennt die Art seiner Adressen nicht; es zählt die, die schon benutzt wurde. Ohne eine gilt die heute übliche.</summary>
    private async Task<ScriptPubKeyType> TypeAsync(WalletAddress key, CancellationToken cancellationToken)
    {
        foreach (var type in new[] { ScriptPubKeyType.Segwit, ScriptPubKeyType.TaprootBIP86, ScriptPubKeyType.SegwitP2SH, ScriptPubKeyType.Legacy })
            for (var index = 0; index < 3; index++)
                if ((await BitcoinAsync(key.Derive(type, 0, index), cancellationToken)).Used) return type;
        return ScriptPubKeyType.Segwit;
    }

    private async Task<(decimal Amount, bool Used)> BitcoinAsync(string address, CancellationToken cancellationToken)
    {
        for (var tries = 0; ; tries++)
        {
            await Task.Delay(Pause, cancellationToken);
            try
            {
                var root = await http.GetFromJsonAsync<JsonElement>($"{BitcoinHosts[_host]}/address/{address}", cancellationToken);
                var (confirmed, waiting) = (root.GetProperty("chain_stats"), root.GetProperty("mempool_stats"));
                long Net(JsonElement s) => s.GetProperty("funded_txo_sum").GetInt64() - s.GetProperty("spent_txo_sum").GetInt64();
                return ((Net(confirmed) + Net(waiting)) / 100_000_000m, confirmed.GetProperty("tx_count").GetInt64() + waiting.GetProperty("tx_count").GetInt64() > 0);
            }
            catch (Exception ex) when (tries < BitcoinHosts.Length - 1 && (ex is HttpRequestException || ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
            {
                // Gestört oder gebremst: für den Rest des Abrufs gilt der andere Dienst.
                _host = (_host + 1) % BitcoinHosts.Length;
            }
        }
    }

    // --- Ethereum ---

    private async Task<WalletReading> EthereumAsync(string address, CancellationToken cancellationToken)
    {
        var owner = address[2..].ToLowerInvariant().PadLeft(64, '0');
        object[] calls =
        [
            Call(0, "eth_getBalance", address, "latest"),
            .. WalletTokens.Ethereum.Select((t, i) => Call(i + 1, "eth_call", new { to = t.Address, data = "0x70a08231" + owner }, "latest")),
        ];
        var root = await PostAsync(EthereumUrl, calls, cancellationToken);
        if (root.ValueKind != JsonValueKind.Array) throw new JsonException("Unerwartete Antwort des Ethereum-Dienstes.");
        var results = root.EnumerateArray().ToDictionary(r => r.GetProperty("id").GetInt32(), r => r.GetProperty("result").GetString()!);
        var balances = new Dictionary<string, decimal> { ["ETH"] = Units(Hex(results[0]), 18) };
        for (var i = 0; i < WalletTokens.Ethereum.Count; i++) Add(balances, WalletTokens.Ethereum[i].Symbol, Units(Hex(results[i + 1]), WalletTokens.Ethereum[i].Decimals));
        return new(balances);
    }

    private static BigInteger Hex(string value) => value.StartsWith("0x", StringComparison.Ordinal) && value.Length > 2
        ? BigInteger.Parse("0" + value[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture) : throw new JsonException("Unlesbarer Betrag des Ethereum-Dienstes.");

    // --- Solana ---

    private async Task<WalletReading> SolanaAsync(string address, CancellationToken cancellationToken)
    {
        var lamports = (await SolanaAsync("getBalance", [address], cancellationToken)).GetProperty("value").GetDecimal();
        var (balances, unknown, warning) = (new Dictionary<string, decimal>(), new HashSet<string>(), (string?)null);
        foreach (var program in WalletTokens.SolanaPrograms)
            foreach (var account in (await SolanaAsync("getTokenAccountsByOwner", [address, new { programId = program }, new { encoding = "jsonParsed" }], cancellationToken)).GetProperty("value").EnumerateArray())
            {
                var info = account.GetProperty("account").GetProperty("data").GetProperty("parsed").GetProperty("info");
                var amount = info.GetProperty("tokenAmount");
                var (raw, decimals, mint) = (BigInteger.Parse(amount.GetProperty("amount").GetString()!, CultureInfo.InvariantCulture), amount.GetProperty("decimals").GetInt32(), info.GetProperty("mint").GetString()!);
                if (raw == 0) continue;
                if (WalletTokens.Solana.FirstOrDefault(t => t.Address == mint) is { } token) Add(balances, token.Symbol, Units(raw, decimals));
                // Ein einzelnes unteilbares Stück ist ein Sammlerstück (NFT), kein Coin.
                else if (decimals > 0) unknown.Add(mint);
            }

        try
        {
            var stakes = await SolanaAsync("getProgramAccounts",
            [
                WalletTokens.SolanaStake,
                // Stelle 44: wer das gestakte Guthaben abheben darf.
                new { encoding = "base64", dataSlice = new { offset = 0, length = 0 }, filters = new[] { new { memcmp = new { offset = 44, bytes = address } } } },
            ], cancellationToken);
            lamports += stakes.EnumerateArray().Sum(s => s.GetProperty("account").GetProperty("lamports").GetDecimal());
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            warning = "Gestaktes SOL ließ sich diesmal nicht abfragen und fehlt.";
        }

        Add(balances, "SOL", lamports / 1_000_000_000m);
        return new(balances, unknown.Count, warning);
    }

    private async Task<JsonElement> SolanaAsync(string method, object[] parameters, CancellationToken cancellationToken)
    {
        await Task.Delay(Pause, cancellationToken);
        var root = await PostAsync(SolanaUrl, Call(1, method, parameters), cancellationToken);
        return root.TryGetProperty("result", out var result) ? result : throw new JsonException($"Der Solana-Dienst beantwortet {method} nicht.");
    }

    private static object Call(int id, string method, params object[] parameters) => new { jsonrpc = "2.0", id, method, @params = parameters };

    private async Task<JsonElement> PostAsync(string url, object body, CancellationToken cancellationToken)
    {
        using var response = await http.PostAsJsonAsync(url, body, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
    }

    /// <summary>Große Mengen passen nicht als ganze Zahl in <see cref="decimal"/>, deshalb getrennt nach Stück und Bruchteil.</summary>
    private static decimal Units(BigInteger raw, int decimals)
    {
        var one = BigInteger.Pow(10, decimals);
        return (decimal)(raw / one) + (decimal)(raw % one) / (decimal)one;
    }

    private static void Add(Dictionary<string, decimal> balances, string symbol, decimal amount)
    {
        if (amount != 0) balances[symbol] = balances.GetValueOrDefault(symbol) + amount;
    }
}
