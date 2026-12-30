using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Common;

namespace KryptoSteuer.Importers.Kraken;

/// <summary>Kraken nennt manche Coins mit eigenen Kürzeln und führt gestaktes Guthaben unter Endungen wie <c>.S</c>.</summary>
public static partial class KrakenAssets
{
    private static readonly Dictionary<string, string> Names = new(StringComparer.Ordinal)
    {
        ["XXBT"] = "BTC", ["XBT"] = "BTC", ["XXDG"] = "DOGE", ["XDG"] = "DOGE", ["XETC"] = "ETC", ["XETH"] = "ETH", ["ETH2"] = "ETH", ["XLTC"] = "LTC", ["XMLN"] = "MLN", ["XREP"] = "REP",
        ["XXLM"] = "XLM", ["XXMR"] = "XMR", ["XXRP"] = "XRP", ["XZEC"] = "ZEC", ["ZAUD"] = "AUD", ["ZCAD"] = "CAD", ["ZEUR"] = "EUR", ["ZGBP"] = "GBP", ["ZJPY"] = "JPY", ["ZUSD"] = "USD",
    };

    /// <summary>Gebührengutschriften; sie sind weder Geld noch Coin.</summary>
    public static bool IsFeeCredit(string asset) => asset.Equals("KFEE", StringComparison.OrdinalIgnoreCase);

    public static string Coin(string asset)
    {
        var name = asset.Trim().ToUpperInvariant();
        if (Suffix().Match(name) is { Success: true } m)
            // „DOT28.S“ ist DOT mit 28 Tagen Bindung.
            name = Locked().Replace(m.Groups[1].Value, "$1");
        return Names.GetValueOrDefault(name, name);
    }

    [GeneratedRegex(@"^(.+)\.(S|M|B|F|P|HOLD)$")]
    private static partial Regex Suffix();

    [GeneratedRegex(@"^([A-Z]{3,})\d{2}$")]
    private static partial Regex Locked();
}

/// <summary>
/// Verarbeitet das Kontobuch von Kraken. <c>amount</c> ist die Änderung ohne Gebühr, <c>fee</c> geht zusätzlich ab. Beide Seiten eines Handels tragen dieselbe <c>refid</c>.
/// Kraken nennt die Liste der Arten offen: Unbekanntes steht immer zur Prüfung an.
/// </summary>
public sealed class KrakenApiImporter : EntryBundleImporter
{
    public const string SourceName = "kraken-api";

    /// <summary>So lange darf die zweite Seite eines Handels auf sich warten lassen.</summary>
    private static readonly TimeSpan Settling = TimeSpan.FromMinutes(5);

    private static readonly HashSet<string> Paired = new(StringComparer.Ordinal) { "trade", "spend", "receive", "conversion" };

    /// <summary>Umbuchungen zwischen frei verfügbarem und gestaktem Guthaben desselben Kontos.</summary>
    private static readonly HashSet<string> Internal = new(StringComparer.Ordinal)
    {
        "spottostaking", "stakingfromspot", "stakingtospot", "spotfromstaking", "allocation", "deallocation", "autoallocation", "autoallocate", "migration",
    };

    public override string Source => SourceName;
    public override AccountPreset Preset { get; } = new("Kraken", "Kraken", AccountType.Exchange, "IE");
    protected override string Prefix => "kraken";
    public override IReadOnlyList<SourceId> TwinsOf(string externalId) => [new(KrakenCsvImporter.SourceName, externalId)];

    /// <summary>Ob Einträge dieser Art paarweise kommen und über die <c>refid</c> zusammengehören.</summary>
    internal static bool IsPaired(string type) => Paired.Contains(type);

    /// <summary>Fasst die Einträge je Vorgang zusammen. Fehlt einem ganz frischen Handel noch eine Seite, kommt er erst mit dem nächsten Abruf.</summary>
    public static IEnumerable<EntryGroup> Group(IReadOnlyDictionary<string, JsonElement> ledger, DateTimeOffset now) => ledger
        .GroupBy(e => Paired.Contains(Text(e.Value, "type") ?? "") && Text(e.Value, "refid") is { Length: > 0 } reference ? reference : e.Key, StringComparer.Ordinal)
        .Select(g => (Group: new EntryGroup(g.Key, [.. g.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => e.Value)]), Trade: Paired.Contains(Text(g.First().Value, "type") ?? "")))
        .Where(g => !g.Trade || g.Group.Entries.Select(e => Math.Sign(Number(e, "amount"))).Distinct().Count(s => s != 0) == 2 || g.Group.Entries.Max(TimeOf) < now - Settling)
        .Select(g => g.Group);

    private static DateTimeOffset TimeOf(JsonElement e) => DateTimeOffset.FromUnixTimeMilliseconds((long)(Number(e, "time") * 1000m));

    private protected override IReadOnlyList<Transaction> Normalize(IReadOnlyList<JsonElement> entries, ImportTxBuilder b) => Book(entries, b);

    internal static IReadOnlyList<Transaction> Book(IReadOnlyList<JsonElement> entries, ImportTxBuilder b)
    {
        var rows = entries.Select(e => (Coin: KrakenAssets.Coin(Text(e, "asset") ?? ""), Amount: Number(e, "amount"), Fee: Number(e, "fee"), Credit: KrakenAssets.IsFeeCredit(Text(e, "asset") ?? "")))
            .Where(r => !r.Credit).ToList();
        var time = entries.Min(TimeOf);
        var (type, subtype) = ((Text(entries[0], "type") ?? "").ToLowerInvariant(), (Text(entries[0], "subtype") ?? "").ToLowerInvariant());
        var label = subtype.Length > 0 ? $"{type}/{subtype}" : type;
        if (rows.Count == 0) return b.One(b.Ignored(time, label, "Gebührengutschrift von Kraken"));

        List<TransactionLeg> legs = [.. rows.Where(r => r.Amount != 0).Select(r => Signed(b, r.Coin, r.Amount)), .. rows.Where(r => r.Fee != 0).Select(r => Fee(b, r.Coin, r.Fee))];
        if (legs.Count == 0) return b.One(b.Ignored(time, label, "Betrag 0"));
        if (entries.Any(e => Text(e, "aclass") is { } c && c != "currency")) return b.One(b.Review(time, label, legs, $"Kraken: '{label}' ist kein Coin und keine Währung"));

        if (Paired.Contains(type)) return b.One(Trade(b, time, label, rows, legs));
        var (coin, amount, fee, _) = rows[0];
        return b.One(type switch
        {
            "deposit" when amount > 0 => b.Build(TransactionType.Deposit, time, legs, note: Fiat.Is(coin) ? "Einzahlung Guthaben" : $"Einzahlung {coin}"),
            "withdrawal" when amount < 0 => b.Build(TransactionType.Withdrawal, time, legs, note: Fiat.Is(coin) ? "Auszahlung Guthaben" : $"Auszahlung {coin}"),
            "transfer" or "staking" or "earn" when Internal.Contains(subtype) => b.Ignored(time, label, "Umbuchung zwischen frei verfügbarem und gestaktem Guthaben"),
            "staking" or "earn" when amount > 0 && subtype == "airdrop" => b.Build(TransactionType.Airdrop, time, legs, note: $"Airdrop {coin}"),
            // Den Anteil von Kraken bekommt der Nutzer nie; zugeflossen ist der Rest.
            "staking" or "earn" when amount > fee && subtype is "" or "reward" => b.Build(TransactionType.Staking, time, [Signed(b, coin, amount - fee)], note: $"Staking {coin}"),
            "reward" when amount > 0 => b.Build(TransactionType.Bonus, time, legs, note: "Bonus von Kraken"),
            "dividend" when amount > 0 && subtype == "airdrop" => b.Build(TransactionType.Airdrop, time, legs, note: $"Airdrop {coin}"),
            "margin" when amount == 0 => b.Build(TransactionType.Fee, time, [Fee(b, coin, fee, isFee: false)], note: "Gebühr für eine Margin-Position"),
            "margin" => b.Build(TransactionType.FuturesPnL, time, legs, note: "Ergebnis einer Margin-Position"),
            "rollover" or "interest" when amount <= 0 && fee >= 0 => b.Build(TransactionType.Fee, time, [Fee(b, coin, fee - amount, isFee: false)], note: "Zinsen für eine Margin-Position"),
            // Die Gegenseite steht im Konto „Kraken Futures“; ohne dieses Konto fragt die Prüfung nach dem Übertrag.
            "transfer" when subtype == "spottofutures" && amount < 0 => b.Build(TransactionType.Withdrawal, time, legs, note: $"Übertrag {coin} zu Kraken Futures"),
            "transfer" when subtype == "spotfromfutures" && amount > 0 => b.Build(TransactionType.Deposit, time, legs, note: $"Übertrag {coin} von Kraken Futures oder Gutschrift nach einer Abspaltung"),
            "transfer" => b.Review(time, label, legs, $"Übertrag {coin} bei Kraken: vermutlich ein anderes eigenes Konto oder eine Gutschrift nach einer Abspaltung"),
            _ => b.Review(time, label, legs, $"Unbekannte Buchungsart '{label}' bei Kraken"),
        });
    }

    private static Transaction Trade(ImportTxBuilder b, DateTimeOffset time, string label, List<(string Coin, decimal Amount, decimal Fee, bool Credit)> rows, List<TransactionLeg> legs)
    {
        var coins = rows.GroupBy(r => r.Coin).Select(g => (Coin: g.Key, Amount: g.Sum(r => r.Amount), Fee: g.Sum(r => r.Fee))).ToList();
        var (paid, got) = (coins.Where(c => c.Amount < 0).ToList(), coins.Where(c => c.Amount > 0).ToList());
        if (coins.All(c => c.Amount == 0 && c.Fee == 0)) return b.Ignored(time, label, "Umbenennung innerhalb des Kontos");
        if (paid.Count != 1 || got.Count != 1) return b.Review(time, label, legs, "Handel bei Kraken ohne genau eine bezahlte und eine erhaltene Seite");
        var type = TradeType(paid[0].Coin, got[0].Coin);
        return b.Build(type, time, [Signed(b, got[0].Coin, got[0].Amount), Signed(b, paid[0].Coin, paid[0].Amount), .. coins.Where(c => c.Fee != 0).Select(c => Fee(b, c.Coin, c.Fee))],
            note: type == TransactionType.Buy ? $"Kauf {got[0].Coin}" : type == TransactionType.Sell ? $"Verkauf {paid[0].Coin}" : $"Tausch {paid[0].Coin} in {got[0].Coin}");
    }
}
