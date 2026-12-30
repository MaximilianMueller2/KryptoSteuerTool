using System.Globalization;
using System.Text.Json;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Common;

namespace KryptoSteuer.Importers.Bybit;

/// <summary>
/// Verarbeitet das gespeicherte Bündel der Bybit-API (<see cref="BybitBundle"/>). Zuordnung der Buchungsarten: docs/04-importe.md.
/// Beträge kommen aus <c>change</c>, der tatsächlichen Änderung des Guthabens (laut Doku <c>cashFlow + funding - fee</c>).
/// </summary>
public sealed class BybitApiImporter : IImporter
{
    public const string SourceName = "bybit-api";
    /// <summary>Weicht der Preis aus den Beträgen stärker vom gemeldeten Kurs ab, wird die Ausführung geprüft statt still gebucht.</summary>
    private const decimal PriceTolerance = 0.02m;

    public string Source => SourceName;
    public int? HistoryLimitDays => (int)BybitFetcher.MaxHistory.TotalDays;
    public AccountPreset Preset { get; } = new("Bybit", "Bybit", AccountType.Exchange, "AT");

    public bool CanHandle(ImportInput input)
    {
        try
        {
            using var doc = JsonDocument.Parse(input.Content);
            return BybitJson.Text(doc.RootElement, "format") == BybitBundle.Format;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public ImportPeriod? DeclaredPeriod(ImportInput input)
    {
        using var doc = JsonDocument.Parse(input.Content);
        var root = doc.RootElement;
        return BybitJson.Text(root, "complete") == bool.TrueString
            ? new ImportPeriod(Moment(root, "coveredFrom"), Moment(root, "to")) : null;
    }

    private static DateTimeOffset Moment(JsonElement e, string name) =>
        DateTimeOffset.Parse(BybitJson.Text(e, name)!, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);

    public IEnumerable<RawRecord> Parse(ImportInput input, ImportContext context)
    {
        using var doc = JsonDocument.Parse(input.Content);
        var index = 0;
        foreach (var entry in doc.RootElement.GetProperty("entries").EnumerateArray())
        {
            index++;
            context.RowsRead++;
            var payload = entry.GetRawText();
            yield return new RawRecord
            {
                Source = Source,
                ExternalId = $"bybit:{IdOf(entry)}",
                Payload = payload,
                FileHash = context.FileHash,
                ContentHash = IdempotencyKey.Sha256Hex(payload),
                LineNumber = index,
                ImportRunId = context.ImportRunId,
                ImportedAtUtc = context.ImportedAtUtc,
            };
        }
    }

    /// <summary>Unabhängig davon, ob ein Gegenstück gefunden wurde: derselbe Eintrag muss beim nächsten Abruf wiedererkannt werden.</summary>
    private static string IdOf(JsonElement entry)
    {
        var kind = BybitJson.Text(entry, "kind")!;
        var row = entry.GetProperty("rows")[0];
        string Id(string name) => BybitJson.Text(row, name) is { Length: > 0 } id ? id : IdempotencyKey.Sha256Hex(row.GetRawText());
        return kind switch
        {
            BybitBundle.Trade => $"{kind}:{BybitJson.Text(row, "symbol")}:{Id("tradeId")}",
            BybitBundle.Deposit or BybitBundle.InternalDeposit => $"{kind}:{Id("id")}",
            BybitBundle.Withdrawal => $"{kind}:{Id("withdrawId")}",
            BybitBundle.Convert => $"{kind}:{Id("exchangeTxId")}",
            _ when kind.EndsWith(BybitBundle.Funding, StringComparison.Ordinal) => $"{BybitBundle.Funding}:{Id("currcCursor")}",
            _ => $"{BybitBundle.Log}:{BybitBundle.LogKey(row)}",
        };
    }

    public IReadOnlyList<Transaction> Normalize(RawRecord record, ImportContext context)
    {
        using var doc = JsonDocument.Parse(record.Payload);
        var entry = doc.RootElement;
        var kind = BybitJson.Text(entry, "kind")!;
        var rows = entry.GetProperty("rows").EnumerateArray().ToList();
        var matched = BybitJson.Text(entry, "matched") == bool.TrueString;
        var b = new ImportTxBuilder(record, context);
        try
        {
            return kind switch
            {
                BybitBundle.Trade => b.One(Fill(b, rows)),
                BybitBundle.Deposit => b.One(Incoming(b, rows[0], "successAt", $"on-chain: {BybitJson.Text(rows[0], "chain")}")),
                BybitBundle.InternalDeposit => b.One(Incoming(b, rows[0], "createdTime", "von einem anderen Bybit-Nutzer")),
                BybitBundle.Withdrawal => b.One(Outgoing(b, rows[0])),
                BybitBundle.Convert => b.One(Exchange(b, BybitJson.Time(rows[0], "createdAt"), "Umtausch (Convert)",
                    BybitJson.Coin(rows[0], "fromCoin"), Positive(rows[0], "fromAmount"), BybitJson.Coin(rows[0], "toCoin"), Positive(rows[0], "toAmount"))),
                BybitBundle.Funding => b.One(FundingRow(b, rows[0], matched)),
                BybitBundle.Log => LogRow(b, rows[0], matched),
                $"{BybitBundle.Pair}:{BybitBundle.Log}" => b.One(Exchange(b, BybitBundle.LogTime(rows[0]), "Umtausch",
                    BybitJson.Coin(rows[0], "currency"), -BybitBundle.Change(rows[0]), BybitJson.Coin(rows[1], "currency"), BybitBundle.Change(rows[1]))),
                $"{BybitBundle.Pair}:{BybitBundle.Funding}" => b.One(Exchange(b, BybitJson.Time(rows[0], "createTime"), "Umtausch",
                    BybitJson.Coin(rows[0], "currency"), -BybitBundle.FundingAmount(rows[0]), BybitJson.Coin(rows[1], "currency"), BybitBundle.FundingAmount(rows[1]))),
                _ => throw new ImportRowException($"Unbekannte Art '{kind}'."),
            };
        }
        catch (FormatException ex)
        {
            throw new ImportRowException(ex.Message);
        }
    }

    // ---- Kauf, Verkauf, Tausch ---------------------------------------------------------------------------

    /// <summary>Eine Ausführung am Spotmarkt: je Coin eine Zeile; die Gebühr steckt in <c>change</c> und wird getrennt ausgewiesen.</summary>
    internal static Transaction Fill(ImportTxBuilder b, List<JsonElement> rows)
    {
        var time = BybitBundle.LogTime(rows[0]);
        var symbol = BybitJson.Text(rows[0], "symbol") ?? "";
        var coins = rows.GroupBy(r => BybitJson.Coin(r, "currency")).Select(g =>
        {
            var change = g.Sum(BybitBundle.Change);
            // Eine negative Gebühr ist eine Vergütung und bleibt Teil des Betrags.
            var fee = g.Sum(r => Math.Max(0m, BybitJson.Number(r, "fee") ?? 0m));
            return (Coin: g.Key, Gross: change + fee, Fee: fee);
        }).ToList();

        var paid = coins.Where(c => c.Gross < 0).ToList();
        var got = coins.Where(c => c.Gross > 0).ToList();
        if (paid.Count != 1 || got.Count != 1)
            return b.Review(time, "TRADE", [.. coins.Where(c => c.Gross != 0).Select(c => Signed(b, c.Coin, c.Gross))], $"Ausführung {symbol} ohne beide Seiten, bitte prüfen");

        return Exchange(b, time, symbol, paid[0].Coin, -paid[0].Gross, got[0].Coin, got[0].Gross,
            [.. coins.Where(c => c.Fee > 0).Select(c => b.Leg(c.Coin, c.Fee, LegDirection.Out, isFee: true))], PriceFits(rows[0], symbol, paid[0], got[0]));
    }

    private static bool PriceFits(JsonElement row, string symbol, (string Coin, decimal Gross, decimal Fee) paid, (string Coin, decimal Gross, decimal Fee) got)
    {
        if (BybitJson.Number(row, "tradePrice") is not { } price || price <= 0) return true;
        var (basis, quote) = symbol.StartsWith(got.Coin, StringComparison.OrdinalIgnoreCase) ? (got.Gross, -paid.Gross) : (-paid.Gross, got.Gross);
        return Math.Abs(quote / basis - price) <= price * PriceTolerance;
    }

    internal static Transaction Exchange(
        ImportTxBuilder b, DateTimeOffset time, string note, string fromCoin, decimal from, string toCoin, decimal to, TransactionLeg[]? fees = null, bool plausible = true)
    {
        var type = IsFiat(fromCoin) ? TransactionType.Buy : IsFiat(toCoin) ? TransactionType.Sell : TransactionType.Trade;
        return b.Build(type, time, [b.Leg(toCoin, to, LegDirection.In), b.Leg(fromCoin, from, LegDirection.Out), .. fees ?? []],
            plausible ? TransactionStatus.Ok : TransactionStatus.NeedsReview, plausible ? note : $"{note}: Die Beträge passen nicht zum gemeldeten Kurs, bitte prüfen");
    }

    // ---- Ein- und Auszahlungen ---------------------------------------------------------------------------

    private static Transaction Incoming(ImportTxBuilder b, JsonElement row, string timeField, string note) =>
        b.Build(TransactionType.Deposit, BybitJson.Time(row, timeField), [b.Leg(BybitJson.Coin(row, "coin"), Positive(row, "amount"), LegDirection.In)], note: note);

    private static Transaction Outgoing(ImportTxBuilder b, JsonElement row)
    {
        var coin = BybitJson.Coin(row, "coin");
        var legs = new List<TransactionLeg> { b.Leg(coin, Positive(row, "amount"), LegDirection.Out) };
        if (BybitJson.Number(row, "withdrawFee") is { } fee and > 0m) legs.Add(b.Leg(coin, fee, LegDirection.Out, isFee: true));
        return b.Build(TransactionType.Withdrawal, BybitJson.Time(row, "createTime"), legs,
            note: BybitJson.Text(row, "withdrawType") == "1" ? "an einen anderen Bybit-Nutzer" : $"on-chain: {BybitJson.Text(row, "chain")}");
    }

    // ---- Handelskonto ------------------------------------------------------------------------------------

    internal static IReadOnlyList<Transaction> LogRow(ImportTxBuilder b, JsonElement row, bool matched)
    {
        var type = BybitJson.Text(row, "type") ?? "";
        var category = BybitJson.Text(row, "category") ?? "";
        var time = BybitBundle.LogTime(row);
        var coin = BybitJson.Coin(row, "currency");
        var change = BybitBundle.Change(row);
        var note = BybitJson.Text(row, "symbol") is { Length: > 0 } symbol ? $"{type} {symbol}" : type;

        if (matched) return b.One(b.Ignored(time, type, "Umbuchung innerhalb von Bybit, schon an anderer Stelle gebucht"));

        // Perpetuals und Futures: Gewinn oder Verlust, Gebühr und Funding getrennt
        if ((category is "linear" or "inverse") && type is "TRADE" or "SETTLEMENT" or "DELIVERY" or "LIQUIDATION" or "ADL")
        {
            var fee = BybitJson.Number(row, "fee") ?? 0m;
            var funding = BybitJson.Number(row, "funding") ?? 0m;
            // Rest statt cashFlow: so ergibt die Summe immer genau die Änderung des Guthabens. Eine negative Gebühr (Vergütung) zählt zum Ergebnis.
            var result = change - funding + Math.Max(0m, fee);
            var legs = new List<TransactionLeg>();
            if (result != 0) legs.Add(Signed(b, coin, result));
            if (fee > 0) legs.Add(b.Leg(coin, fee, LegDirection.Out, isFee: result != 0));

            var list = new List<Transaction>();
            if (legs.Count > 0)
                list.Add(b.Build(result == 0 ? TransactionType.Fee : type == "LIQUIDATION" ? TransactionType.Liquidation : TransactionType.FuturesPnL, time, legs, note: note));
            if (funding != 0)
                list.Add(b.Build(TransactionType.FundingFee, time, [Signed(b, coin, funding)], note: note, externalIdSuffix: ":funding"));
            return list.Count > 0 ? list : b.One(b.Ignored(time, type, "Betrag 0"));
        }

        if (change == 0) return b.One(b.Ignored(time, type, "Betrag 0"));
        List<TransactionLeg> leg = [Signed(b, coin, change)];
        return b.One(type switch
        {
            "AIRDROP" when change > 0 => b.Build(TransactionType.Airdrop, time, leg, note: note),
            "BONUS" or "BONUS_TRANSFER_IN" or "FEE_REFUND" when change > 0 => b.Build(TransactionType.Bonus, time, leg, note: note),
            "BYUSDT_INTEREST" when change > 0 => b.Build(TransactionType.Interest, time, leg, note: note),
            "INTEREST" when change < 0 => b.Build(TransactionType.Fee, time, leg, note: "Zinsen für geliehenes Guthaben"),
            _ when IsSavings(type) => b.Ignored(time, type, "Umbuchung zwischen Handelskonto und Bybit Earn"),
            "TRANSFER_IN" or "TRANSFER_OUT" => b.Review(time, type, leg, $"Übertrag {coin} ohne Gegenstück, vermutlich ein Bybit-Unterkonto. Lege dafür ein eigenes Konto an oder ordne ihn zu"),
            _ => b.Review(time, type, leg, $"Unbekannte Buchungsart '{type}' bei Bybit"),
        });
    }

    // ---- Funding-Konto -----------------------------------------------------------------------------------

    private static Transaction FundingRow(ImportTxBuilder b, JsonElement row, bool matched)
    {
        var name = BybitJson.Text(row, "descriptionEn") is { Length: > 0 } d ? d : BybitJson.Text(row, "showBusiTypeEn") ?? "";
        var text = $"{BybitJson.Text(row, "showBusiTypeEn")} {name}".ToLowerInvariant();
        var time = BybitJson.Time(row, "createTime");
        var coin = BybitJson.Coin(row, "currency");
        var amount = BybitBundle.FundingAmount(row);
        if (matched) return b.Ignored(time, name, "Umbuchung innerhalb von Bybit, schon an anderer Stelle gebucht");
        if (amount == 0) return b.Ignored(time, name, "Betrag 0");

        bool Has(params string[] words) => words.Any(text.Contains);
        List<TransactionLeg> leg = [Signed(b, coin, amount)];
        TransactionType? type = amount > 0
            ? Has("interest", "yield") ? Has("on-chain", "onchain", "staking") ? TransactionType.Staking : TransactionType.Interest
            : Has("airdrop") ? TransactionType.Airdrop
            : Has("bonus", "voucher", "coupon", "rebate", "cashback") ? TransactionType.Bonus
            : IsFiat(coin) && Has("deposit") ? TransactionType.Deposit
            : null
            : IsFiat(coin) && Has("withdraw") ? TransactionType.Withdrawal : null;
        if (type is { } known) return b.Build(known, time, leg, note: name);
        if (Has("earn", "saving", "staking") && Has("subscri", "redeem", "redemption", "refund", "principal"))
            return b.Ignored(time, name, "Umbuchung zwischen Funding-Konto und Bybit Earn");
        return b.Review(time, name, leg, $"„{name}“ bei Bybit: bitte prüfen, was das war");
    }

    // ---- Hilfen ------------------------------------------------------------------------------------------

    private static bool IsSavings(string type) =>
        (type.Contains("STAKING", StringComparison.Ordinal) || type.StartsWith("ONCHAINEARN", StringComparison.Ordinal) || type.StartsWith("FIXED_SAVING", StringComparison.Ordinal))
        && (type.EndsWith("SUBSCRIPTION", StringComparison.Ordinal) || type.EndsWith("REDEMPTION", StringComparison.Ordinal) || type.EndsWith("REFUND", StringComparison.Ordinal));

    private static TransactionLeg Signed(ImportTxBuilder b, string coin, decimal amount) =>
        b.Leg(coin, Math.Abs(amount), amount < 0 ? LegDirection.Out : LegDirection.In);

    private static decimal Positive(JsonElement row, string name) =>
        BybitJson.Number(row, name) is { } v and > 0m ? v : throw new ImportRowException($"Feld '{name}' muss größer als 0 sein.");

    private static bool IsFiat(string symbol) => symbol is "EUR" or "USD" or "GBP" or "CHF" or "PLN" or "CZK" or "SEK" or "DKK" or "NOK" or "HUF" or "RON" or "BGN";
}
