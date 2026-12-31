using System.Globalization;
using System.Text.Json;
using KryptoSteuer.Application.Exchanges;

namespace KryptoSteuer.Importers.Bybit;

/// <summary>Prüfung des Keys: UID und Hinweise (Rechte, Ablauf).</summary>
public sealed record BybitKeyInfo(string? UserId, IReadOnlyList<string> Warnings);

/// <summary>Ruft die Endpunkte in den erlaubten Zeitfenstern und Seiten ab (nur lesend).</summary>
public sealed class BybitFetcher(IBybitClient client)
{
    /// <summary>Das Handelsprotokoll reicht laut Bybit zwei Jahre zurück; ein Tag Abstand vermeidet abgelehnte Anfragen.</summary>
    public static readonly TimeSpan MaxHistory = TimeSpan.FromDays(729);
    public const string FundingSection = "Funding-Konto", ConvertSection = "Umtausch (Convert)";
    /// <summary>Schutz vor einer Endlosschleife.</summary>
    private const int MaxPages = 5000;
    private static readonly TimeSpan Week = TimeSpan.FromDays(7), Month = TimeSpan.FromDays(29);

    public async Task<BybitKeyInfo> CheckKeyAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var info = await client.GetAsync("/v5/user/query-api", [], cancellationToken);
        if (BybitJson.Text(info, "uta") == "0")
            throw new BybitApiException("Konto", "Das ist noch ein altes Konto ohne „Unified Trading Account“. Bybit liefert dafür kein Protokoll; stelle das Konto bei Bybit um oder nutze die Vorlage.");

        var warnings = new List<string>();
        if (BybitJson.Text(info, "readOnly") != "1")
            warnings.Add("Dieser API-Key darf mehr als lesen. Lege bei Bybit besser einen Key mit „Read-Only“ an.");
        if (DateTimeOffset.TryParse(BybitJson.Text(info, "expiredAt"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var end) && end > now)
            warnings.Add($"Dieser API-Key gilt bis {end:dd.MM.yyyy}. Danach brauchst du bei Bybit einen neuen; deine Buchungen bleiben erhalten.");
        return new(BybitJson.Text(info, "userID") is { Length: > 0 } id && id != "0" ? id : null, warnings);
    }

    /// <summary>
    /// Handelsprotokoll, Ein- und Auszahlungen sind Pflicht. Funding-Konto und Umtausch dürfen ausfallen und kommen dann als <c>null</c> zurück:
    /// Der Rest ist trotzdem richtig, nur nicht vollständig.
    /// </summary>
    public async Task<BybitFetchResult> FetchAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken)
    {
        var funding = await OptionalAsync(() => WindowsAsync("/v5/asset/fundinghistory", "createTimeFrom", "createTimeTo", seconds: true, Week, 100, [], from, to, cancellationToken));
        var converts = await OptionalAsync(() => ConvertsAsync(cancellationToken));
        return new(
            await WindowsAsync("/v5/account/transaction-log", "startTime", "endTime", false, Week, 50, [new("accountType", "UNIFIED")], from, to, cancellationToken),
            await WindowsAsync("/v5/asset/deposit/query-record", "startTime", "endTime", false, Month, 50, [], from, to, cancellationToken),
            await WindowsAsync("/v5/asset/deposit/query-internal-record", "startTime", "endTime", false, Month, 50, [], from, to, cancellationToken),
            await WindowsAsync("/v5/asset/withdraw/query-record", "startTime", "endTime", false, Month, 50, [new("withdrawType", "2")], from, to, cancellationToken),
            converts, funding);
    }

    /// <summary>Handelskonto, Funding-Konto und angelegte Bestände (Earn). Fehlt ein Teil, gibt es keinen Kontostand statt eines falschen.</summary>
    public async Task<ExchangeStanding> StandingAsync(CancellationToken cancellationToken)
    {
        var totals = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        var open = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        void Add(JsonElement row, params (string Field, int Sign)[] fields) => Sum(totals, row, fields);
        void Sum(Dictionary<string, decimal> target, JsonElement row, params (string Field, int Sign)[] fields)
        {
            try
            {
                var amount = fields.Sum(f => f.Sign * (BybitJson.Number(row, f.Field) ?? (f.Sign < 0 ? 0m : throw new FormatException($"Feld {f.Field} fehlt."))));
                if (amount != 0) target[BybitJson.Coin(row, "coin")] = target.GetValueOrDefault(BybitJson.Coin(row, "coin")) + amount;
            }
            catch (FormatException ex)
            {
                throw new BybitApiException("Antwort", $"Der Kontostand ist nicht lesbar. {ex.Message}");
            }
        }

        var trading = await client.GetAsync("/v5/account/wallet-balance", [new("accountType", "UNIFIED")], cancellationToken);
        foreach (var account in Rows(trading, "list"))
            foreach (var coin in Rows(account, "coin"))
            {
                Add(coin, ("walletBalance", 1), ("spotBorrow", -1));
                // Laut Doku nicht im walletBalance enthalten; leer oder fehlend heißt: nichts offen.
                if (BybitJson.Text(coin, "unrealisedPnl") is { Length: > 0 }) Sum(open, coin, ("unrealisedPnl", 1));
            }

        var fund = await client.GetAsync("/v5/asset/transfer/query-account-coins-balance", [new("accountType", "FUND")], cancellationToken);
        foreach (var coin in Rows(fund, "balance")) Add(coin, ("walletBalance", 1));

        foreach (var category in new[] { "FlexibleSaving", "OnChain" })
            foreach (var position in Rows(await client.GetAsync("/v5/earn/position", [new("category", category)], cancellationToken), "list")) Add(position, ("amount", 1));

        return new ExchangeStanding(totals, open) { Positions = await PositionsAsync(open.Keys, cancellationToken) };
    }

    /// <summary>Offene Futures der Coins, die ein offenes Ergebnis haben; <c>null</c>, wenn Bybit sie nicht nennt.</summary>
    private async Task<IReadOnlyList<FuturesPosition>?> PositionsAsync(IEnumerable<string> coins, CancellationToken cancellationToken)
    {
        var positions = new List<FuturesPosition>();
        foreach (var coin in coins)
        {
            var category = coin is "USDT" or "USDC" ? "linear" : "inverse";
            var rows = await OptionalAsync(async () => Rows(await client.GetAsync("/v5/position/list", [new("category", category), new("settleCoin", coin)], cancellationToken), "list").ToList());
            if (rows is null) return null;
            foreach (var p in rows)
            {
                decimal? Of(string field) => decimal.TryParse(BybitJson.Text(p, field), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;
                if (Of("size") is null or 0) continue;
                positions.Add(new(BybitJson.Text(p, "symbol") ?? "?", BybitJson.Text(p, "side") != "Sell", coin, Of("size"), Of("positionIM"), Of("leverage"), Of("avgPrice"), Of("markPrice"), Of("unrealisedPnl")));
            }
        }

        return positions;
    }

    private static async Task<IReadOnlyList<JsonElement>?> OptionalAsync(Func<Task<List<JsonElement>>> fetch)
    {
        try
        {
            return await fetch();
        }
        catch (BybitApiException ex) when (!ex.UnknownKey && ex.Code != "33004")
        {
            return null;
        }
    }

    private async Task<List<JsonElement>> WindowsAsync(
        string path, string fromName, string toName, bool seconds, TimeSpan size, int limit, IReadOnlyList<KeyValuePair<string, string>> fixedQuery,
        DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken)
    {
        var rows = new List<JsonElement>();
        // Neuestes Fenster zuerst: Fehlt ein Recht, zeigt es sich beim ersten Aufruf.
        for (var end = to; end > from; end -= size)
        {
            var start = end - size > from ? end - size : from;
            string Unix(DateTimeOffset t) => (seconds ? t.ToUnixTimeSeconds() : t.ToUnixTimeMilliseconds()).ToString(CultureInfo.InvariantCulture);
            var cursor = "";
            for (var page = 1; ; page++)
            {
                if (page > MaxPages) throw new BybitApiException("Antwort", "Der Verlauf ist zu lang für einen Abruf.");
                var result = await client.GetAsync(path,
                [
                    .. fixedQuery, new(fromName, Unix(start)), new(toName, Unix(end)), new("limit", limit.ToString(CultureInfo.InvariantCulture)),
                    .. cursor.Length > 0 ? new KeyValuePair<string, string>[] { new("cursor", cursor) } : [],
                ], cancellationToken);
                var items = Rows(result, "list").Concat(Rows(result, "rows")).ToList();
                rows.AddRange(items);
                var next = BybitJson.Text(result, "nextPageCursor") ?? "";
                if (items.Count == 0 || next.Length == 0 || next == cursor) break;
                cursor = next;
            }
        }

        return rows;
    }

    private async Task<List<JsonElement>> ConvertsAsync(CancellationToken cancellationToken)
    {
        const int limit = 100;
        var rows = new List<JsonElement>();
        for (var page = 1; page <= MaxPages; page++)
        {
            var items = Rows(await client.GetAsync("/v5/asset/exchange/query-convert-history",
                [new("index", page.ToString(CultureInfo.InvariantCulture)), new("limit", limit.ToString(CultureInfo.InvariantCulture))], cancellationToken), "list").ToList();
            rows.AddRange(items);
            if (items.Count < limit) break;
        }

        return rows;
    }

    private static IEnumerable<JsonElement> Rows(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array ? list.EnumerateArray().Select(x => x.Clone()) : [];
}
