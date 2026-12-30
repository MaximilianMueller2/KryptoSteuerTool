using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace KryptoSteuer.Importers.Bybit;

/// <summary>Antworten eines Abrufs, wie Bybit sie geliefert hat.</summary>
public sealed record BybitFetchResult(
    IReadOnlyList<JsonElement> Log, IReadOnlyList<JsonElement> Deposits, IReadOnlyList<JsonElement> InternalDeposits,
    IReadOnlyList<JsonElement> Withdrawals, IReadOnlyList<JsonElement>? Converts, IReadOnlyList<JsonElement>? Funding);

/// <summary>
/// Fasst einen Abruf zu Einträgen zusammen, aus denen je eine Buchung wird. Bybit führt dieselbe Bewegung mehrfach: eine Einzahlung steht im
/// Einzahlungsverlauf, im Funding-Konto und als Übertrag im Handelskonto. Hier wird jede Zeile ihrem Gegenstück zugeordnet (gleicher Coin, gleiche
/// Richtung, gleicher Betrag, höchstens ein Tag Abstand); nur was kein Gegenstück hat, wird eine eigene Buchung. So hängt nichts daran, wie Bybit
/// eine Umbuchung benennt. Die Originalzeilen bleiben unverändert im Eintrag.
/// </summary>
public static class BybitBundle
{
    public const string Format = "kryptosteuer-bybit-bundle/1";
    public const string Trade = "trade", Log = "log", Funding = "funding", Deposit = "deposit", InternalDeposit = "internal-deposit",
        Withdrawal = "withdrawal", Convert = "convert", Pair = "pair";

    /// <summary>Eine frische Umbuchung ohne Gegenstück kommt erst beim nächsten Abruf, denn die andere Seite kann noch fehlen.</summary>
    public static readonly TimeSpan Settling = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan MaxDistance = TimeSpan.FromDays(1);
    private static readonly string[] ConversionTypes = ["CURRENCY_BUY", "CURRENCY_SELL", "CONVERT"];

    internal static bool IsConversionType(string type) => ConversionTypes.Contains(type);

    private sealed class Movement(string coin, decimal amount, DateTimeOffset time)
    {
        /// <summary>Vorzeichen aus Sicht des Kontos, zu dem die gesuchte Zeile gehört.</summary>
        public decimal Amount { get; } = amount;
        public string Coin { get; } = coin;
        public DateTimeOffset Time { get; } = time;
        public bool Used { get; set; }
    }

    public static string Build(DateTimeOffset from, DateTimeOffset to, BybitFetchResult r, BybitSite site)
    {
        var entries = new JsonArray();
        void Add(string kind, bool matched, params JsonElement[] rows) => entries.Add(new JsonObject
        {
            ["kind"] = kind, ["matched"] = matched, ["rows"] = new JsonArray([.. rows.Select(x => JsonNode.Parse(x.GetRawText()))]),
        });

        // Bewegungen von und nach außen
        var external = new List<Movement>();
        foreach (var d in Distinct(r.Deposits, "id").Where(IsCredited))
        {
            Add(Deposit, false, d);
            external.Add(new(BybitJson.Coin(d, "coin"), BybitJson.Number(d, "amount") ?? 0, BybitJson.Time(d, "successAt")));
        }

        foreach (var d in Distinct(r.InternalDeposits, "id").Where(d => BybitJson.Text(d, "status") == "2"))
        {
            Add(InternalDeposit, false, d);
            external.Add(new(BybitJson.Coin(d, "coin"), BybitJson.Number(d, "amount") ?? 0, BybitJson.Time(d, "createdTime")));
        }

        foreach (var w in Distinct(r.Withdrawals, "withdrawId").Where(w => BybitJson.Text(w, "status")?.ToLowerInvariant() is "success" or "blockchainconfirmed"))
        {
            Add(Withdrawal, false, w);
            external.Add(new(BybitJson.Coin(w, "coin"), -(BybitJson.Number(w, "amount") ?? 0) - (BybitJson.Number(w, "withdrawFee") ?? 0), BybitJson.Time(w, "createTime")));
        }

        var fundingConverts = new List<Movement>();
        var tradingConverts = new List<Movement>();
        foreach (var c in Distinct(r.Converts ?? [], "exchangeTxId").Where(c => BybitJson.Text(c, "exchangeStatus") == "success" && BybitJson.Time(c, "createdAt") >= from))
        {
            Add(Convert, false, c);
            var list = BybitJson.Text(c, "accountType") == "eb_convert_uta" ? tradingConverts : fundingConverts;
            var time = BybitJson.Time(c, "createdAt");
            list.Add(new(BybitJson.Coin(c, "fromCoin"), -(BybitJson.Number(c, "fromAmount") ?? 0), time));
            list.Add(new(BybitJson.Coin(c, "toCoin"), BybitJson.Number(c, "toAmount") ?? 0, time));
        }

        // Handelskonto: Zeilen einer Ausführung gehören zusammen, Überträge haben ein Gegenstück im Funding-Konto.
        var log = r.Log.DistinctBy(LogKey).ToList();
        foreach (var fill in log.Where(IsSpotFill).GroupBy(x => (BybitJson.Text(x, "tradeId"), BybitJson.Text(x, "symbol"))))
            Add(Trade, false, [.. fill.OrderBy(x => BybitJson.Text(x, "currency"), StringComparer.Ordinal)]);

        var transfers = new List<(JsonElement Row, Movement Funding)>();
        var conversions = new List<JsonElement>();
        foreach (var row in log.Where(x => !IsSpotFill(x)))
        {
            var type = BybitJson.Text(row, "type") ?? "";
            if (type is "TRANSFER_IN" or "TRANSFER_OUT") transfers.Add((row, new(BybitJson.Coin(row, "currency"), -Change(row), LogTime(row))));
            else if (!ConversionTypes.Contains(type)) Add(Log, false, row);
            else if (Take(tradingConverts, BybitJson.Coin(row, "currency"), Change(row), LogTime(row))) Add(Log, true, row);
            else conversions.Add(row);
        }

        AddPairs(conversions, LogTime, x => BybitJson.Coin(x, "currency"), Change, Log);

        // Funding-Konto: erst mit Bewegungen von außen und Umtausch abgleichen, dann mit den Überträgen
        var fundingRows = Distinct(r.Funding ?? [], "currcCursor").ToList();
        var counterparts = transfers.Select(t => t.Funding).ToList();
        var open = new List<JsonElement>();
        foreach (var row in fundingRows)
        {
            var (coin, amount, time) = (BybitJson.Coin(row, "currency"), FundingAmount(row), BybitJson.Time(row, "createTime"));
            if (Take(external, coin, amount, time) || Take(fundingConverts, coin, amount, time) || Take(counterparts, coin, amount, time)) Add(Funding, true, row);
            else if (to - time >= Settling) open.Add(row);
        }

        AddPairs([.. open.Where(IsConversion)], x => BybitJson.Time(x, "createTime"), x => BybitJson.Coin(x, "currency"), FundingAmount, Funding);
        foreach (var row in open.Where(x => !IsConversion(x))) Add(Funding, false, row);

        foreach (var (row, movement) in transfers)
        {
            // Ein- und Auszahlungen können auch direkt über das Handelskonto laufen.
            var matched = movement.Used || Take(external, movement.Coin, -movement.Amount, movement.Time) || r.Funding is null;
            if (matched || to - movement.Time >= Settling) Add(Log, matched, row);
        }

        return new JsonObject
        {
            ["format"] = Format,
            ["from"] = from.ToString("O", CultureInfo.InvariantCulture),
            ["coveredFrom"] = site.CoveredFrom(from).ToString("O", CultureInfo.InvariantCulture),
            ["to"] = to.ToString("O", CultureInfo.InvariantCulture),
            ["complete"] = r.Funding is not null && r.Converts is not null,
            ["entries"] = entries,
        }.ToJsonString();

        // Genau ein Abgang und ein Zugang im selben Augenblick sind ein Umtausch; alles andere bleibt einzeln und wird geprüft.
        void AddPairs(IReadOnlyList<JsonElement> rows, Func<JsonElement, DateTimeOffset> time, Func<JsonElement, string> coin, Func<JsonElement, decimal> amount, string kind)
        {
            foreach (var g in rows.GroupBy(time))
            {
                var pair = g.OrderBy(amount).ToArray();
                if (pair.Length == 2 && amount(pair[0]) < 0 && amount(pair[1]) > 0 && coin(pair[0]) != coin(pair[1])) Add(Pair + ":" + kind, false, pair);
                else foreach (var row in pair) Add(kind, false, row);
            }
        }
    }

    private static IEnumerable<JsonElement> Distinct(IEnumerable<JsonElement> rows, string id) =>
        rows.DistinctBy(x => BybitJson.Text(x, id) is { Length: > 0 } value ? value : x.GetRawText());

    internal static decimal Change(JsonElement row) => BybitJson.Number(row, "change") ?? 0;
    internal static DateTimeOffset LogTime(JsonElement row) => BybitJson.Time(row, "transactionTime");

    internal static decimal FundingAmount(JsonElement row) =>
        Math.Abs(BybitJson.Number(row, "txnAmt") ?? 0) * (BybitJson.Text(row, "ioDirection") == "O" ? -1 : 1);

    /// <summary>Das Feld <c>id</c> ist nicht eindeutig: im Beispiel der Doku tragen zwei verschiedene Zeilen dieselbe.</summary>
    internal static string LogKey(JsonElement row) => string.Join(':',
        new[] { "id", "type", "currency", "tradeId", "transactionTime" }.Select(n => BybitJson.Text(row, n) ?? ""));

    // 3 = gutgeschrieben, 70012 = nach Prüfung weiterhin gültig, 10012 = dem Funding-Konto gutgeschrieben
    private static bool IsCredited(JsonElement d) => BybitJson.Text(d, "status") is "3" or "70012" or "10012";

    private static bool IsSpotFill(JsonElement x) =>
        BybitJson.Text(x, "category") == "spot" && BybitJson.Text(x, "type") == "TRADE" && !string.IsNullOrEmpty(BybitJson.Text(x, "tradeId"));

    private static bool IsConversion(JsonElement row) =>
        $"{BybitJson.Text(row, "showBusiTypeEn")} {BybitJson.Text(row, "descriptionEn")}".Contains("convert", StringComparison.OrdinalIgnoreCase);

    private static bool Take(List<Movement> movements, string coin, decimal amount, DateTimeOffset time)
    {
        var best = movements.Where(m => !m.Used && m.Coin == coin && m.Amount == amount && (m.Time - time).Duration() <= MaxDistance)
            .MinBy(m => (m.Time - time).Duration());
        if (best is null) return false;
        return best.Used = true;
    }
}
