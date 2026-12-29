using System.Globalization;
using System.Text.Json;

namespace KryptoSteuer.Application.Imports;

/// <summary>
/// Sucht in der Rohzeile einer Börse den Zeitpunkt der Buchung, wenn die Zeile sonst nicht lesbar ist. So steht sie wenigstens im richtigen Steuerjahr.
/// </summary>
public static class PayloadTime
{
    private static readonly HashSet<string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        "time", "ts", "date", "timestamp", "cTime", "createdTime", "createTime", "created_at", "createdAt", "execTime", "trade_time", "tradeTime", "transactionTime", "transactTime", "executedAt", "successAt",
    };

    private static readonly DateTimeOffset Earliest = new(2009, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static DateTimeOffset? Find(string payload)
    {
        try
        {
            using var doc = JsonDocument.Parse(payload);
            return Find(doc.RootElement);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static DateTimeOffset? Find(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.Object => e.EnumerateObject().Where(p => Names.Contains(p.Name)).Select(p => Read(p.Value)).FirstOrDefault(t => t is not null)
            ?? e.EnumerateObject().Select(p => Find(p.Value)).FirstOrDefault(t => t is not null),
        JsonValueKind.Array => e.EnumerateArray().Select(Find).FirstOrDefault(t => t is not null),
        _ => null,
    };

    private static DateTimeOffset? Read(JsonElement value)
    {
        var text = value.ValueKind == JsonValueKind.String ? value.GetString() : value.ValueKind == JsonValueKind.Number ? value.GetRawText() : null;
        DateTimeOffset? found = null;
        if (decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var n))
            // Sekunden oder Millisekunden seit 1970; andere Zahlen sind kein Zeitpunkt.
            found = n is >= 1e9m and < 1e11m ? DateTimeOffset.UnixEpoch.AddSeconds((double)n) : n is >= 1e12m and < 1e14m ? DateTimeOffset.FromUnixTimeMilliseconds((long)n) : null;
        else if (DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var t)) found = t;
        return found >= Earliest ? found : null;
    }
}
