using System.Globalization;
using System.Text.Json;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Common;

namespace KryptoSteuer.Importers.Kraken;

/// <summary>
/// Verarbeitet das Kontobuch von Kraken Futures (<c>account-log</c>). Maßgeblich ist immer die Änderung des Guthabens (<c>new_balance − old_balance</c>); Gebühr und Funding werden
/// daraus getrennt ausgewiesen, sodass die Summe stimmt. Zu jedem Handel gibt es eine zweite Zeile für die Größe der Position, sie bewegt kein Geld.
/// Unbekanntes steht immer zur Prüfung an. Annahmen: docs/04-importe.md.
/// </summary>
public sealed class KrakenFuturesImporter : EntryBundleImporter
{
    public const string SourceName = "kraken-futures-api";
    private const string Conversion = "conversion";
    /// <summary>Kraken nennt Guthaben als Kommazahl mit begrenzter Genauigkeit; der Rest wäre Rauschen.</summary>
    private const int Digits = 12;

    /// <summary>So lange darf die zweite Seite eines Umtauschs auf sich warten lassen.</summary>
    private static readonly TimeSpan Settling = TimeSpan.FromMinutes(5);

    public override string Source => SourceName;
    public override AccountPreset Preset { get; } = new("Kraken Futures", "Kraken Futures", AccountType.Exchange, "IE");
    protected override string Prefix => "kraken-futures";

    /// <summary>Jeder Eintrag ist ein Vorgang; nur ein Umtausch besteht aus zwei. Fehlt einem ganz frischen Umtausch eine Seite, kommt er mit dem nächsten Abruf.</summary>
    public static IEnumerable<EntryGroup> Group(IEnumerable<JsonElement> logs, DateTimeOffset now) => logs
        .GroupBy(e => Kind(e) == Conversion && !IsPosition(e) ? $"{Conversion}:{Text(e, "execution") ?? Text(e, "date")}" : Id(e), StringComparer.Ordinal)
        .Select(g => g.OrderBy(e => Number(e, "id")).ToList())
        .Where(g => Kind(g[0]) != Conversion || IsPosition(g[0]) || g.Count > 1 || Moment(g[0], "date") < now - Settling)
        .Select(g => new EntryGroup(Id(g[0]), g));

    /// <summary>Die laufende Nummer zählt je Konto; die Kennung dazu hält zwei Konten auseinander.</summary>
    private static string Id(JsonElement e) => $"{Text(e, "booking_uid")}:{Text(e, "id")}";

    private static string Kind(JsonElement e) => (Text(e, "info") ?? "").Trim().ToLowerInvariant();

    /// <summary>Kontrakte heißen zum Beispiel <c>pf_xbtusd</c>, Guthaben <c>xbt</c> oder <c>usd</c>.</summary>
    private static bool IsPosition(JsonElement e) => Text(e, "asset") is { } asset && (asset.Contains('_') || asset == Text(e, "contract"));

    internal static DateTimeOffset TimeOf(JsonElement e) => Moment(e, "date");

    private static decimal Optional(JsonElement e, string name) => Text(e, name) is null ? 0m : Math.Round(Number(e, name), Digits);

    private static decimal Change(JsonElement e) => Math.Round(Number(e, "new_balance") - Number(e, "old_balance"), Digits);

    private protected override IReadOnlyList<Transaction> Normalize(IReadOnlyList<JsonElement> entries, ImportTxBuilder b)
    {
        var e = entries[0];
        var (kind, time) = (Kind(e), Moment(e, "date"));
        if (IsPosition(e)) return b.One(b.Ignored(time, kind, $"Größe der Position {Text(e, "asset")!.ToUpperInvariant()}, kein Geld"));
        if (Text(e, "asset") is not { Length: > 0 } asset) throw new ImportRowException("Feld asset fehlt.");
        if (KrakenAssets.IsFeeCredit(asset)) return b.One(b.Ignored(time, kind, "Gebührengutschrift von Kraken"));
        if (entries.Count > 1) return b.One(Exchange(entries, b, time));

        var (coin, change) = (KrakenAssets.Coin(asset), Change(e));
        if (change == 0) return b.One(b.Ignored(time, kind, "Betrag 0"));
        // Gebühr und Funding gelten nur in der Währung des Eintrags; sonst bleibt alles im Ergebnis.
        var same = Text(e, "collateral") is not { Length: > 0 } collateral || KrakenAssets.Coin(collateral) == coin;
        var fee = same ? Math.Max(0m, Optional(e, "fee")) + Math.Max(0m, Optional(e, "liquidation_fee")) : 0m;
        List<TransactionLeg> whole = [Signed(b, coin, change)];

        return kind switch
        {
            "futures trade" or "futures assignment" or "futures assignor" or "futures assignee" or "futures_unwind" or "futures unwind bankrupt" or "futures unwind counterparty" or "settlement" =>
                Result(b, TransactionType.FuturesPnL, time, coin, change, fee, same ? Optional(e, "realized_funding") : 0m, Note("Futures", e)),
            "futures liquidation" or "futures partial liquidation" or "covered liquidation" =>
                Result(b, TransactionType.Liquidation, time, coin, change, fee, same ? Optional(e, "realized_funding") : 0m, Note("Liquidation", e)),
            _ when kind == "funding rate change" || kind.StartsWith("funding rate payment", StringComparison.Ordinal) =>
                b.One(b.Build(TransactionType.FundingFee, time, whole, note: Note("Funding", e))),
            "deposit" or "cross-exchange transfer" when change > 0 => b.One(b.Build(TransactionType.Deposit, time, whole, note: $"Übertrag {coin} zu Kraken Futures")),
            "withdrawal" or "cross-exchange transfer" when change + fee < 0 => b.One(b.Build(TransactionType.Withdrawal, time,
                [Signed(b, coin, change + fee), .. fee > 0 ? new[] { Fee(b, coin, fee) } : []], note: $"Übertrag {coin} von Kraken Futures")),
            "transfer" => b.One(b.Ignored(time, kind, "Umbuchung zwischen Guthaben bei Kraken Futures")),
            "transfers fee" when change < 0 => b.One(b.Build(TransactionType.Fee, time, whole, note: "Gebühr für einen Übertrag")),
            "interest payment" when change < 0 => b.One(b.Build(TransactionType.Fee, time, whole, note: "Zinsen für geliehenes Guthaben")),
            "interest payment" or "interest payment credit" when change > 0 && !Fiat.Is(coin) => b.One(b.Build(TransactionType.Interest, time, whole, note: $"Zinsen {coin}")),
            "fee credit" or "referral" or "revenue share" when change > 0 && !Fiat.Is(coin) => b.One(b.Build(TransactionType.Bonus, time, whole, note: $"Gutschrift {coin} von Kraken")),
            "interest payment" or "interest payment credit" or "fee credit" or "referral" or "revenue share" when change > 0 =>
                b.One(b.Review(time, kind, whole, $"Gutschrift in {coin} bei Kraken Futures ('{kind}'): Geld statt Coins, sie ist in der Krypto-Berechnung nicht enthalten")),
            Conversion => b.One(b.Review(time, kind, whole, "Umtausch bei Kraken Futures ohne Gegenseite")),
            _ => b.One(b.Review(time, kind, whole, $"Unbekannte Buchungsart '{kind}' bei Kraken Futures")),
        };
    }

    /// <summary>Ergebnis, Gebühr und Funding. Eine reine Gebühr in Dollar zählt als Ergebnis: Als allgemeine Gebühr in einer Landeswährung würde sie in der Berechnung der Futures fehlen.</summary>
    private static List<Transaction> Result(ImportTxBuilder b, TransactionType type, DateTimeOffset time, string coin, decimal change, decimal fee, decimal funding, string note)
    {
        // Der Rest statt realized_pnl: So ergibt die Summe immer genau die Änderung des Guthabens. Eine Vergütung statt einer Gebühr zählt zum Ergebnis.
        var result = change - funding + fee;
        var list = new List<Transaction>();
        if (result != 0) list.Add(b.Build(type, time, [Signed(b, coin, result), .. fee > 0 ? new[] { Fee(b, coin, fee) } : []], note: note));
        else if (fee > 0) list.Add(b.Build(Fiat.Is(coin) ? type : TransactionType.Fee, time, [Fee(b, coin, fee, isFee: false)], note: $"{note}, Handelsgebühr"));
        if (funding != 0) list.Add(b.Build(TransactionType.FundingFee, time, [Signed(b, coin, funding)], note: note, externalIdSuffix: ":funding"));
        return list;
    }

    private static Transaction Exchange(IReadOnlyList<JsonElement> entries, ImportTxBuilder b, DateTimeOffset time)
    {
        var coins = entries.Where(e => !KrakenAssets.IsFeeCredit(Text(e, "asset") ?? "")).GroupBy(e => KrakenAssets.Coin(Text(e, "asset") ?? "")).Select(g => (Coin: g.Key, Amount: g.Sum(Change))).Where(c => c.Amount != 0).ToList();
        if (coins.Count == 0) return b.Ignored(time, Conversion, "Betrag 0");
        var (paid, got) = (coins.Where(c => c.Amount < 0).ToList(), coins.Where(c => c.Amount > 0).ToList());
        if (paid.Count != 1 || got.Count != 1) return b.Review(time, Conversion, [.. coins.Select(c => Signed(b, c.Coin, c.Amount))], "Umtausch bei Kraken Futures ohne genau eine bezahlte und eine erhaltene Seite");
        return b.Build(TradeType(paid[0].Coin, got[0].Coin), time, [Signed(b, got[0].Coin, got[0].Amount), Signed(b, paid[0].Coin, paid[0].Amount)], note: $"Umtausch {paid[0].Coin} in {got[0].Coin}");
    }

    private static string Note(string what, JsonElement e) => Text(e, "contract") is { Length: > 0 } contract ? $"{what} {contract.ToUpper(CultureInfo.InvariantCulture)}" : what;
}
