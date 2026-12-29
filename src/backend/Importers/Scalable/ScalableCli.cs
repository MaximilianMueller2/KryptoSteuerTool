using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using KryptoSteuer.Application.Exchanges;

namespace KryptoSteuer.Importers.Scalable;

/// <summary>Kurs eines Papiers in Euro.</summary>
public sealed record PaperQuote(string Isin, decimal EurPrice, DateTimeOffset AtUtc);

/// <param name="Trades">Zeitpunkte der jüngsten Käufe und Verkäufe.</param>
public sealed record ScalableReport(decimal CashEur, IReadOnlyList<StandingPaper> Papers, IReadOnlyDictionary<string, decimal> Coins, IReadOnlyList<PaperQuote> Quotes, IReadOnlyList<DateTimeOffset> Trades);

/// <summary>
/// Liest die JSON-Antworten von „sc“, dem offiziellen Kommandozeilenprogramm von Scalable Capital (Version 1.5.1). Feldnamen und Hülle stammen aus dessen offenem Quelltext,
/// eine echte Antwort lag beim Bau nicht vor. Fehlt eine Angabe, gilt sie als unbekannt und nie als 0.
/// </summary>
public static partial class ScalableCli
{
    public static ScalableReport Read(JsonElement holdings, JsonElement cash, JsonElement? transactions, JsonElement? quotes)
    {
        var depot = Result(holdings);
        if (!depot.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array) throw Unexpected();
        var papers = items.EnumerateArray().Select(Paper).OfType<StandingPaper>().ToList();

        // Coins führt Scalable als Papiere. Sie zählen nur einmal, falls sie auch im Depot stehen.
        var coins = new Dictionary<string, decimal>();
        foreach (var coin in List(depot, "crypto_items"))
        {
            var etps = List(coin, "etp_positions").ToList();
            foreach (var etp in etps)
                if (Text(etp, "isin") is { } isin && papers.All(p => p.Isin != isin) && etp.TryGetProperty("position", out var p) && Number(p, "filled") is > 0 and var filled)
                    papers.Add(new StandingPaper(isin, Text(etp, "name") ?? isin, filled));
            if (etps.Count == 0 && Text(coin, "ticker") is { } ticker && coin.TryGetProperty("position", out var position) && Number(position, "filled") is > 0 and var amount) coins[ticker.ToUpperInvariant()] = amount;
        }

        var found = papers.Where(p => p is { EurPrice: not null, PricedAtUtc: not null, Bond: false }).Select(p => new PaperQuote(p.Isin, p.EurPrice!.Value, p.PricedAtUtc!.Value)).ToList();
        if (quotes is { ValueKind: JsonValueKind.Object } q)
            foreach (var item in List(Data(q), "items"))
                if (Text(item, "status") == "ok" && !IsBond(item) && Text(item, "isin") is { } isin && item.TryGetProperty("quote", out var quote) && Text(quote, "currency") == "EUR"
                    && Number(quote, "mid_price") is > 0 and var price && Time(quote, "timestamp_utc") is { } at) found.Add(new(isin, price, at));

        return new(Number(Result(cash), "cash_balance") ?? throw new ExchangeSyncException("Scalable nennt gerade kein Guthaben. Der letzte Stand bleibt."), papers, coins,
            found.GroupBy(f => f.Isin).Select(g => g.MaxBy(f => f.AtUtc)!).ToList(), transactions is { ValueKind: JsonValueKind.Object } t ? Trades(Result(t)).ToList() : []);
    }

    /// <summary>Verständlicher Text zum Fehlercode des Programms.</summary>
    public static string ProblemOf(string code) => code switch
    {
        "no_session" or "refresh_relogin_required" or "session_changed" => "Die Anmeldung bei Scalable ist abgelaufen. Starte das Abruf-Skript noch einmal, es führt dich durch die Anmeldung.",
        "auth_grant_not_enabled" => "Der Zugang für das Programm ist in deinem Scalable-Profil noch nicht freigeschaltet.",
        "no_answer" => "Das Programm von Scalable hat nicht geantwortet. Prüfe, ob es sich starten lässt.",
        "not_read_only" => "Die Anmeldung bei Scalable erlaubt auch Aufträge, deshalb wurde nichts abgerufen. Starte das Abruf-Skript noch einmal, es meldet dich nur zum Lesen an.",
        "rate_limited" => "Scalable lässt gerade keine weiteren Abfragen zu. Der nächste Abruf versucht es erneut.",
        "network_error" or "refresh_retryable" or "backend_http_error" => "Scalable ist gerade nicht erreichbar. Der nächste Abruf versucht es erneut.",
        _ => $"Das Programm von Scalable meldet einen Fehler ({(Code().IsMatch(code) ? code : "unbekannt")}).",
    };

    private static StandingPaper? Paper(JsonElement e)
    {
        var isin = Text(e, "isin") ?? throw Unexpected();
        if (Number(e, "quantity") is not { } filled || filled <= 0) return null;
        var bond = IsBond(e);
        // Anleihen nennen ihren Kurs oft in Prozent; der Wert, den Scalable selbst ausrechnet, stimmt immer.
        var price = Text(e, "valuation_currency") == "EUR" && Number(e, "valuation") is > 0 and var value ? value / filled
            : !bond && Text(e, "quote_currency") == "EUR" ? Number(e, "quote_mid_price") : null;
        return new(isin, Text(e, "name") ?? isin, filled, price is > 0 ? price : null, Time(e, "quote_timestamp_utc"), bond ? null : Number(e, "fifo_price"), bond);
    }

    private static bool IsBond(JsonElement e) => Text(e, "security_type")?.Contains("BOND", StringComparison.OrdinalIgnoreCase) == true;

    private static IEnumerable<DateTimeOffset> Trades(JsonElement result) =>
        from t in List(result, "items")
        where Text(t, "summary_type") == "BrokerSecurityTransactionSummary" && !(t.TryGetProperty("is_cancellation", out var c) && c.ValueKind == JsonValueKind.True) && !Unfinished().IsMatch(Text(t, "status") ?? "")
        let at = Time(t, "last_event_datetime")
        where at is not null
        select at.Value;

    /// <summary>Hülle jeder Antwort: <c>{"ok":true,"command":…,"data":…}</c>, bei einem Fehler <c>{"ok":false,"error":{"code":…}}</c>.</summary>
    private static JsonElement Data(JsonElement envelope)
    {
        if (envelope.ValueKind != JsonValueKind.Object) throw Unexpected();
        if (envelope.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.False)
            throw new ExchangeSyncException(ProblemOf(envelope.TryGetProperty("error", out var error) ? Text(error, "code") ?? "" : ""));
        return envelope.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object ? data : throw Unexpected();
    }

    private static JsonElement Result(JsonElement envelope) => Data(envelope).TryGetProperty("result", out var r) && r.ValueKind == JsonValueKind.Object ? r : throw Unexpected();

    private static ExchangeSyncException Unexpected() => new("Das Programm von Scalable hat unerwartet geantwortet. Vielleicht ist eine neuere Version installiert, als die App kennt.");

    private static string? Text(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString()) ? v.GetString()!.Trim() : null;

    /// <summary>Beträge kommen als Zahl oder als Text mit Dezimalpunkt.</summary>
    private static decimal? Number(JsonElement e, string name)
    {
        if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(name, out var v)) return null;
        var text = v.ValueKind switch { JsonValueKind.Number => v.GetRawText(), JsonValueKind.String => v.GetString(), _ => null };
        return decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;
    }

    private static DateTimeOffset? Time(JsonElement e, string name) =>
        DateTimeOffset.TryParse(Text(e, name), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var at) ? at : null;

    private static IEnumerable<JsonElement> List(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray() : [];

    [GeneratedRegex("^[a-z_]{1,60}$")]
    private static partial Regex Code();

    [GeneratedRegex("CANCEL|REJECT|EXPIRE|PENDING|OPEN|CREATED", RegexOptions.IgnoreCase)]
    private static partial Regex Unfinished();
}
