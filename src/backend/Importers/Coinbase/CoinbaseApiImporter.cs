using System.Globalization;
using System.Text.Json;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Common;

namespace KryptoSteuer.Importers.Coinbase;

/// <summary>
/// Verarbeitet die Buchungen von Coinbase (<c>/v2/accounts/{id}/transactions</c>). Ein Handel steht in jedem beteiligten Konto einmal; zusammengehalten wird er
/// über die Nummer des Kaufs, Verkaufs, Tauschs oder der Order. Unbekannte Arten stehen immer zur Prüfung an.
/// </summary>
public sealed class CoinbaseApiImporter : EntryBundleImporter
{
    public const string SourceName = "coinbase-api";

    /// <summary>So lange darf die zweite Seite eines Handels auf sich warten lassen.</summary>
    private static readonly TimeSpan Settling = TimeSpan.FromMinutes(5);

    public override string Source => SourceName;
    public override AccountPreset Preset { get; } = new("Coinbase", "Coinbase", AccountType.Exchange, "LU");
    protected override string Prefix => "coinbase";
    public override bool MatchesByCoin => true;
    public override IReadOnlyList<SourceId> TwinsOf(string externalId) => [new(CoinbaseCsvImporter.SourceName, externalId)];

    public static DateTimeOffset? TimeOf(JsonElement e) =>
        DateTimeOffset.TryParse(Text(e, "created_at"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var t) ? t : null;

    private static string Status(JsonElement e) => (Text(e, "status") ?? "").Trim().ToLowerInvariant();

    /// <summary>Angestoßen, aber noch nicht gebucht. Anfragen an andere („request“) zählen nicht, sie bewegen nichts.</summary>
    public static bool IsOpen(JsonElement e) => Status(e) is "pending" or "waiting_for_clearing" or "waiting_for_signature" && Text(e, "type") != "request";

    private static bool Counts(JsonElement e) => !IsOpen(e) && Status(e) is not ("canceled" or "failed" or "expired") && Text(e, "type") != "request";

    /// <summary>Fasst beide Seiten eines Handels zusammen. Fehlt einem ganz frischen Handel noch eine Seite, kommt er erst mit dem nächsten Abruf.</summary>
    public static IEnumerable<EntryGroup> Group(IEnumerable<JsonElement> entries, DateTimeOffset now) => entries.Where(Counts)
        .GroupBy(e => TradeId(e) ?? Text(e, "id") ?? "", StringComparer.Ordinal)
        .Select(g => (Trade: TradeId(g.First()) is not null, Group: new EntryGroup(g.Key, [.. g.DistinctBy(e => Text(e, "id")).OrderBy(e => Text(e, "id"), StringComparer.Ordinal)])))
        .Where(g => !g.Trade || g.Group.Entries.Select(e => Math.Sign(Amount(e).Amount)).Distinct().Count() > 1 || g.Group.Entries.Max(TimeOf) < now - Settling)
        .Select(g => g.Group);

    /// <summary>Teilausführungen einer Order haben je einen eigenen Zeitpunkt und bleiben getrennt.</summary>
    private static string? TradeId(JsonElement e)
    {
        foreach (var kind in new[] { "buy", "sell", "trade" })
            if (e.TryGetProperty(kind, out var part) && Text(part, "id") is { Length: > 0 } id) return $"{kind}:{id}";
        return e.TryGetProperty("advanced_trade_fill", out var fill) && Text(fill, "order_id") is { Length: > 0 } order ? $"fill:{order}:{TimeOf(e)?.ToUnixTimeSeconds()}" : null;
    }

    private static (string Coin, decimal Amount) Amount(JsonElement e, string name = "amount") =>
        e.TryGetProperty(name, out var money) && Text(money, "currency") is { Length: > 0 } coin ? (coin.ToUpperInvariant(), Number(money, "amount")) : throw new ImportRowException($"Feld {name} fehlt.");

    private protected override IReadOnlyList<Transaction> Normalize(IReadOnlyList<JsonElement> entries, ImportTxBuilder b)
    {
        var first = entries[0];
        var type = (Text(first, "type") ?? "").ToLowerInvariant();
        var time = entries.Select(e => TimeOf(e) ?? throw new ImportRowException("Zeitpunkt created_at fehlt.")).Min();
        List<TransactionLeg> legs = [.. entries.Select(e => Amount(e)).Where(a => a.Amount != 0).Select(a => Signed(b, a.Coin, a.Amount))];
        if (entries.FirstOrDefault(e => Status(e) != "completed") is { ValueKind: JsonValueKind.Object } odd) return b.One(b.Review(time, type, legs, $"Unbekannter Stand '{Status(odd)}' bei Coinbase"));
        if (legs.Count == 0) return b.One(b.Ignored(time, type, "Betrag 0"));

        switch (type)
        {
            case "advanced_trade_fill": return b.One(Fill(b, time, entries, legs));
            case "buy" or "sell" or "trade": return Trade(b, time, type, entries, legs);
        }

        var (coin, amount) = Amount(first);
        return b.One(type switch
        {
            "send" when amount < 0 => Send(b, time, first, coin, amount),
            "send" or "receive" or "fiat_deposit" when amount > 0 => b.Build(TransactionType.Deposit, time, legs, note: Fiat.Is(coin) ? "Einzahlung Guthaben" : $"Einzahlung {coin}"),
            "fiat_withdrawal" when amount < 0 => b.Build(TransactionType.Withdrawal, time, legs, note: "Auszahlung Guthaben"),
            "staking_reward" or "inflation_reward" when amount > 0 => b.Build(TransactionType.Staking, time, legs, note: $"Staking {coin}"),
            "earn_payout" or "interest" when amount > 0 => b.Build(TransactionType.Interest, time, legs, note: $"Belohnung für Guthaben in {coin}"),
            "incentives_rewards_payout" or "subscription_rebate" when amount > 0 => b.Build(TransactionType.Bonus, time, legs, note: "Bonus von Coinbase"),
            "subscription" when amount < 0 => b.Build(TransactionType.Fee, time, legs, note: "Abo bei Coinbase"),
            "staking_transfer" or "unstaking_transfer" or "transfer" or "vault_withdrawal" => b.Ignored(time, type, "Umbuchung zwischen eigenen Konten bei Coinbase"),
            _ => b.Review(time, type, legs, $"Unbekannte Buchungsart '{type}' bei Coinbase"),
        });
    }

    /// <summary>Der Betrag enthält die Netzwerkgebühr.</summary>
    private static Transaction Send(ImportTxBuilder b, DateTimeOffset time, JsonElement e, string coin, decimal amount)
    {
        var fee = e.TryGetProperty("network", out var network) && network.ValueKind == JsonValueKind.Object && network.TryGetProperty("transaction_fee", out var f) && f.ValueKind == JsonValueKind.Object
            && string.Equals(Text(f, "currency"), coin, StringComparison.OrdinalIgnoreCase) ? Math.Abs(Number(f, "amount")) : 0m;
        var sent = Math.Abs(amount);
        if (fee >= sent) fee = 0m;
        return b.Build(TransactionType.Withdrawal, time, [Signed(b, coin, fee - sent), .. fee > 0 ? new[] { Fee(b, coin, fee) } : []], note: $"Auszahlung {coin}");
    }

    private static IReadOnlyList<Transaction> Trade(ImportTxBuilder b, DateTimeOffset time, string type, IReadOnlyList<JsonElement> entries, List<TransactionLeg> legs)
    {
        var (paid, got) = Sides(entries);
        if (paid.Count == 1 && got.Count == 1)
            return b.One(b.Build(TradeType(paid[0].Coin, got[0].Coin), time, [Signed(b, got[0].Coin, got[0].Amount), Signed(b, paid[0].Coin, paid[0].Amount)],
                note: $"{paid[0].Coin} gegen {got[0].Coin}, Betrag samt Gebühr"));

        // Mit Karte oder vom Bankkonto bezahlt: Das Geld lag nie bei Coinbase. Der Betrag steht nur in der Landeswährung des Kontos dabei.
        if (entries.Count == 1 && type is "buy" or "sell" && Amount(entries[0]) is var (coin, amount) && !Fiat.Is(coin) && amount > 0 == (type == "buy")
            && entries[0].TryGetProperty("native_amount", out _) && Amount(entries[0], "native_amount") is var (money, value) && Fiat.Is(money) && value != 0)
        {
            value = Math.Abs(value);
            var bought = type == "buy";
            var trade = b.Build(bought ? TransactionType.Buy : TransactionType.Sell, time, [Signed(b, coin, amount), Signed(b, money, bought ? -value : value)],
                note: bought ? $"Kauf {coin}, Betrag samt Gebühr" : $"Verkauf {coin}, Betrag nach Gebühr");
            return bought ? [trade, b.Build(TransactionType.Deposit, time, [Signed(b, money, value)], note: $"Bezahlt für den Kauf von {coin}", externalIdSuffix: ":deposit")] : [trade];
        }

        return b.One(b.Review(time, type, legs, "Handel bei Coinbase ohne genau eine bezahlte und eine erhaltene Seite"));
    }

    /// <summary>Ausführung einer Order. Ob der Betrag die Gebühr schon enthält, entscheidet der Vergleich mit Menge mal Kurs.</summary>
    private static Transaction Fill(ImportTxBuilder b, DateTimeOffset time, IReadOnlyList<JsonElement> entries, List<TransactionLeg> legs)
    {
        const string Name = "advanced_trade_fill";
        var (paid, got) = Sides(entries);
        var product = Text(entries[0].GetProperty(Name), "product_id")?.Split('-')[0].ToUpperInvariant();
        if (paid.Count != 1 || got.Count != 1 || (paid[0].Coin == product) == (got[0].Coin == product))
            return b.Review(time, Name, legs, "Ausführung bei Coinbase ohne genau eine bezahlte und eine erhaltene Seite");

        var buy = got[0].Coin == product;
        var money = Math.Abs(buy ? paid[0].Amount : got[0].Amount);
        var fills = entries.Where(e => Amount(e).Coin == product).Select(e => (Size: Math.Abs(Amount(e).Amount), Fill: e.GetProperty(Name))).ToList();
        var fee = fills.Sum(f => Text(f.Fill, "commission") is null ? 0m : Math.Abs(Number(f.Fill, "commission")));
        var (gross, plausible) = GrossAmount.Choose(fills.Sum(f => f.Size * Number(f.Fill, "fill_price")), buy ? [money - fee, money] : [money + fee, money]);
        var (paidCoin, gotCoin, quote) = (paid[0].Coin, got[0].Coin, buy ? paid[0].Coin : got[0].Coin);
        return b.Build(TradeType(paidCoin, gotCoin), time,
            [Signed(b, gotCoin, buy ? got[0].Amount : gross), Signed(b, paidCoin, buy ? -gross : paid[0].Amount), .. fee > 0 ? new[] { Fee(b, quote, fee) } : []],
            plausible ? TransactionStatus.Ok : TransactionStatus.NeedsReview, plausible ? $"{paidCoin} gegen {gotCoin}" : $"{paidCoin} gegen {gotCoin}: Der Betrag passt nicht zu Menge mal Kurs, bitte prüfen");
    }

    private static (List<(string Coin, decimal Amount)> Paid, List<(string Coin, decimal Amount)> Got) Sides(IReadOnlyList<JsonElement> entries)
    {
        var sums = entries.Select(e => Amount(e)).GroupBy(a => a.Coin).Select(g => (Coin: g.Key, Amount: g.Sum(a => a.Amount))).ToList();
        return ([.. sums.Where(s => s.Amount < 0)], [.. sums.Where(s => s.Amount > 0)]);
    }
}
