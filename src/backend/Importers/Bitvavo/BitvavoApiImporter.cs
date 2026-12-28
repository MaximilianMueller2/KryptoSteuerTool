using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Common;

namespace KryptoSteuer.Importers.Bitvavo;

/// <summary>
/// Verarbeitet das gespeicherte Bündel der Bitvavo-API (<c>GET /v2/account/history</c>). Jeder Eintrag bleibt als Originaljson erhalten.
/// <c>sent…</c> ist, was das Konto verlassen hat, <c>received…</c>, was angekommen ist, <c>priceAmount</c> der Kurs je Einheit.
/// Ob die Gebühr im bezahlten bzw. erhaltenen Betrag steckt, entscheidet der Vergleich mit Menge mal Kurs.
/// </summary>
public sealed class BitvavoApiImporter : IImporter
{
    public const string SourceName = "bitvavo-api";
    public const string Format = "kryptosteuer-bitvavo-bundle/1";

    /// <summary>Bitvavo gibt es seit 2018; ein Abruf ohne Anfangsdatum liefert die gesamte Historie.</summary>
    public static readonly DateTimeOffset HistoryStart = new(2018, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public string Source => SourceName;
    public bool IsApi => true;
    public IReadOnlyList<SourceId> TwinsOf(string externalId) => [new(BitvavoCsvImporter.SourceName, externalId)];
    public AccountPreset Preset { get; } = new("Bitvavo", "Bitvavo", AccountType.Exchange, "NL");

    public static string BuildBundle(DateTimeOffset from, DateTimeOffset to, IEnumerable<JsonElement> items) => new JsonObject
    {
        ["format"] = Format,
        ["from"] = from.ToString("O", CultureInfo.InvariantCulture),
        ["to"] = to.ToString("O", CultureInfo.InvariantCulture),
        ["items"] = new JsonArray([.. items.Select(i => JsonNode.Parse(i.GetRawText()))]),
    }.ToJsonString();

    public bool CanHandle(ImportInput input)
    {
        try
        {
            using var doc = JsonDocument.Parse(input.Content);
            return doc.RootElement.ValueKind == JsonValueKind.Object && Str(doc.RootElement, "format") == Format;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public ImportPeriod? DeclaredPeriod(ImportInput input)
    {
        using var doc = JsonDocument.Parse(input.Content);
        return Time(doc.RootElement, "from") is { } from && Time(doc.RootElement, "to") is { } to ? new ImportPeriod(from, to) : null;
    }

    public IEnumerable<RawRecord> Parse(ImportInput input, ImportContext context)
    {
        using var doc = JsonDocument.Parse(input.Content);
        var index = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            index++;
            context.RowsRead++;
            var payload = item.GetRawText();
            yield return new RawRecord
            {
                Source = Source,
                ExternalId = Str(item, "transactionId") is { Length: > 0 } id ? $"bitvavo:{id}" : null,
                Payload = payload,
                FileHash = context.FileHash,
                ContentHash = IdempotencyKey.Sha256Hex(payload),
                LineNumber = index,
                ImportRunId = context.ImportRunId,
                ImportedAtUtc = context.ImportedAtUtc,
            };
        }
    }

    public IReadOnlyList<Transaction> Normalize(RawRecord record, ImportContext context)
    {
        using var doc = JsonDocument.Parse(record.Payload);
        var e = doc.RootElement;
        var type = (Str(e, "type") ?? "").ToLowerInvariant();
        var time = Time(e, "executedAt") ?? throw new ImportRowException("Zeitpunkt executedAt fehlt.");
        var sentCoin = Coin(e, "sentCurrency");
        var sent = Math.Abs(Dec(e, "sentAmount") ?? 0m);
        var gotCoin = Coin(e, "receivedCurrency");
        var got = Math.Abs(Dec(e, "receivedAmount") ?? 0m);
        var feeCoin = Coin(e, "feesCurrency");
        var fee = Math.Abs(Dec(e, "feesAmount") ?? 0m);
        var priceCoin = Coin(e, "priceCurrency");
        var price = Dec(e, "priceAmount");
        var b = new ImportTxBuilder(record, context);

        List<TransactionLeg> WithFee(params TransactionLeg[] legs)
        {
            var all = legs.ToList();
            if (fee > 0 && feeCoin.Length > 0) all.Add(b.Leg(feeCoin, fee, LegDirection.Out, isFee: true));
            return all;
        }

        switch (type)
        {
            case "buy" or "sell":
            {
                if (sent == 0 || got == 0 || sentCoin.Length == 0 || gotCoin.Length == 0)
                    throw new ImportRowException("Kauf oder Verkauf ohne beide Beträge.");
                var buy = type == "buy";
                decimal grossSent = sent, grossGot = got;
                bool plausible;
                if (buy)
                    (grossSent, plausible) = GrossAmount.Choose(priceCoin == sentCoin ? price * got : null,
                        feeCoin == sentCoin ? [sent - fee, sent] : [sent]);
                else
                    (grossGot, plausible) = GrossAmount.Choose(priceCoin == gotCoin ? price * sent : null,
                        feeCoin == gotCoin ? [got + fee, got] : [got]);

                var fiat = IsFiat(buy ? sentCoin : gotCoin);
                var tx = fiat ? buy ? TransactionType.Buy : TransactionType.Sell : TransactionType.Trade;
                var what = buy ? $"Kauf {gotCoin}" : $"Verkauf {sentCoin}";
                return b.One(b.Build(tx, time, WithFee(b.Leg(gotCoin, grossGot, LegDirection.In), b.Leg(sentCoin, grossSent, LegDirection.Out)),
                    plausible ? TransactionStatus.Ok : TransactionStatus.NeedsReview,
                    plausible ? what : $"{what}: Der Betrag passt nicht zu Menge mal Kurs, bitte prüfen"));
            }

            case "deposit" when (got > 0 ? got : sent) > 0:
            {
                var coin = got > 0 ? gotCoin : sentCoin;
                return b.One(b.Build(TransactionType.Deposit, time, [b.Leg(coin, got > 0 ? got : sent, LegDirection.In)],
                    note: IsFiat(coin) ? "Einzahlung Guthaben" : $"Einzahlung {coin}"));
            }

            case "withdrawal" when (sent > 0 ? sent : got) > 0:
            {
                var coin = sent > 0 ? sentCoin : gotCoin;
                return b.One(b.Build(TransactionType.Withdrawal, time, WithFee(b.Leg(coin, sent > 0 ? sent : got, LegDirection.Out)),
                    note: IsFiat(coin) ? "Auszahlung Guthaben" : $"Auszahlung {coin}"));
            }

            case "staking" or "fixed_staking" when got > 0:
                return b.One(b.Build(TransactionType.Staking, time, [b.Leg(gotCoin, got, LegDirection.In)], note: $"Staking {gotCoin}"));
        }

        var legs = new List<TransactionLeg>();
        if (got > 0 && gotCoin.Length > 0) legs.Add(b.Leg(gotCoin, got, LegDirection.In));
        if (sent > 0 && sentCoin.Length > 0) legs.Add(b.Leg(sentCoin, sent, LegDirection.Out));
        return b.One(b.Review(time, type, legs, $"Unbekannte Buchungsart '{type}' bei Bitvavo"));
    }

    private static bool IsFiat(string symbol) => symbol is "EUR" or "USD" or "GBP" or "CHF";

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null ? v.ValueKind == JsonValueKind.String ? v.GetString() : v.ToString() : null;

    private static string Coin(JsonElement e, string name) => (Str(e, name) ?? "").Trim().ToUpperInvariant();

    private static decimal? Dec(JsonElement e, string name) =>
        Str(e, name) is not { Length: > 0 } text ? null
        : decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v
        : throw new ImportRowException($"Feld {name}: '{text}' ist keine Zahl.");

    private static DateTimeOffset? Time(JsonElement e, string name) =>
        DateTimeOffset.TryParse(Str(e, name), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var t)
            ? t : null;
}
