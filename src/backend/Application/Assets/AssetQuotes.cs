using System.Globalization;
using System.Text.Json;

namespace KryptoSteuer.Application.Assets;

/// <param name="Price">In Euro je <paramref name="Unit"/> oder in Indexpunkten; <c>null</c>, wenn nur die Veränderung etwas aussagt.</param>
/// <param name="Change24h">Veränderung in 24 Stunden in Prozent, in der Währung des Kontrakts.</param>
/// <param name="Regular">Die Börse, nach der sich der Kontrakt richtet, hat gerade geöffnet. Feiertage kennt die App nicht.</param>
public sealed record LiveAsset(string Id, decimal? Price, string? Unit, double? Change24h, bool Regular, DateTimeOffset AtUtc);

/// <summary>Laufende Kurse der Aktienmärkte und Rohstoffe.</summary>
/// <param name="AtUtc"><c>null</c>, wenn gerade keine Kurse bekannt sind.</param>
public sealed record LiveAssets(DateTimeOffset? AtUtc, IReadOnlyList<LiveAsset> Assets)
{
    public static readonly LiveAssets Empty = new(null, []);
}

/// <summary>
/// Liest die Kursliste der Terminkontrakte von OKX. Die Kontrakte laufen rund um die Uhr und folgen Index oder Rohstoff nur ungefähr; sie dienen allein der Anzeige
/// und gehen weder in Vermögen noch Steuer noch Prognose ein.
/// </summary>
public static class AssetQuotes
{
    public const string Url = "/api/v5/market/tickers?instType=SWAP";
    private const string Suffix = "-USDT-SWAP";

    /// <summary>Älter gilt ein Kurs nicht mehr als laufend.</summary>
    private static readonly TimeSpan MaxAge = TimeSpan.FromHours(1);
    private static readonly TimeZoneInfo NewYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");

    public sealed record Quote(decimal Last, decimal? DayBefore, DateTimeOffset AtUtc);

    /// <exception cref="JsonException">Anderer Aufbau als erwartet.</exception>
    public static IReadOnlyDictionary<string, Quote> Read(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array) throw new JsonException("Unerwartetes Format der Kursliste.");
        var wanted = AssetCatalog.All.Where(a => a.Live is not null).Select(a => a.Live + Suffix).ToHashSet();
        var quotes = new Dictionary<string, Quote>();
        foreach (var row in data.EnumerateArray())
            if (row.TryGetProperty("instId", out var id) && id.GetString() is { } name && wanted.Contains(name) && Number(row, "last") is { } last && Number(row, "ts") is { } at)
                quotes[name[..^Suffix.Length]] = new(last, Number(row, "open24h"), DateTimeOffset.FromUnixTimeMilliseconds((long)at));
        return quotes;
    }

    /// <param name="eurPerUsdt">Ohne ihn bleiben Euro-Preise leer.</param>
    public static IReadOnlyList<LiveAsset> Build(IReadOnlyDictionary<string, Quote> quotes, decimal? eurPerUsdt, DateTimeOffset now) =>
        [.. AssetCatalog.All.Where(a => a.Live is not null && quotes.TryGetValue(a.Live, out var q) && now - q.AtUtc < MaxAge).Select(a =>
        {
            var q = quotes[a.Live!];
            var price = a.Unit switch { null => null, AssetCatalog.Points => q.Last, _ => q.Last * a.LiveFactor * eurPerUsdt is { } euro ? Math.Round(euro, 4) : (decimal?)null };
            return new LiveAsset(a.Id, price, a.Unit, q.DayBefore is { } before ? (double)Math.Round((q.Last / before - 1) * 100, 2) : null, IsRegular(a.Class, now), q.AtUtc);
        })];

    /// <summary>Aktien: Handelstag in New York von 9.30 bis 16 Uhr. Rohstoffe: von Sonntag 18 Uhr bis Freitag 17 Uhr.</summary>
    public static bool IsRegular(AssetClass kind, DateTimeOffset at)
    {
        var local = TimeZoneInfo.ConvertTime(at, NewYork);
        var (day, time) = (local.DayOfWeek, TimeOnly.FromTimeSpan(local.TimeOfDay));
        return kind == AssetClass.Commodities
            ? day switch { DayOfWeek.Saturday => false, DayOfWeek.Sunday => time >= new TimeOnly(18, 0), DayOfWeek.Friday => time < new TimeOnly(17, 0), _ => true }
            : day is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && time >= new TimeOnly(9, 30) && time < new TimeOnly(16, 0);
    }

    private static decimal? Number(JsonElement row, string field) =>
        row.TryGetProperty(field, out var v) && decimal.TryParse(v.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && n > 0 ? n : null;
}
