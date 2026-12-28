using System.Globalization;
using System.Text.Json;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Equities;

namespace KryptoSteuer.Api.Equities;

/// <summary>Tagesschlüsse der Terminkontrakte auf Aktien bei OKX (öffentlich, ohne Anmeldung). Es gibt sie meist erst seit 2026. Übertragen wird nur das Kürzel.</summary>
public sealed class OkxStocks(HttpClient http, IEquityStore store, TimeProvider clock) : IStockCandles
{
    /// <summary>OKX kennzeichnet Aktien selbst; „CL“ ist dort Öl und fällt so heraus.</summary>
    private const string Stocks = "3", ListKey = "okx-list";
    private const int PageSize = 100, MaxPages = 6;
    private static readonly TimeSpan ListAge = TimeSpan.FromDays(1);

    public async Task<IReadOnlyList<SeriesPoint>> GetAsync(string ticker, CancellationToken cancellationToken)
    {
        if (!await IsListedAsync(ticker, cancellationToken)) return [];
        var points = new List<SeriesPoint>();
        var older = "";
        for (var page = 0; page < MaxPages; page++)
        {
            using var doc = JsonDocument.Parse(await http.GetStringAsync($"/api/v5/market/history-candles?instId={Uri.EscapeDataString(ticker)}-USDT-SWAP&bar=1Dutc&limit={PageSize}{older}", cancellationToken));
            var rows = doc.RootElement.GetProperty("data").EnumerateArray().Select(r => r.EnumerateArray().Select(c => c.GetString()!).ToArray()).ToArray();
            // Das letzte Feld sagt, ob der Tag abgeschlossen ist.
            points.AddRange(rows.Where(r => r[^1] == "1").Select(r => new SeriesPoint(
                DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeMilliseconds(long.Parse(r[0], CultureInfo.InvariantCulture)).UtcDateTime), decimal.Parse(r[4], NumberStyles.Float, CultureInfo.InvariantCulture))));
            if (rows.Length < PageSize) break;
            older = $"&after={rows[^1][0]}";
        }

        return [.. points.OrderBy(p => p.Day)];
    }

    public async Task<bool> IsListedAsync(string ticker, CancellationToken cancellationToken) => (await ListAsync(cancellationToken)).Contains(ticker);

    private async Task<IReadOnlyCollection<string>> ListAsync(CancellationToken cancellationToken)
    {
        if (await store.LoadAsync(ListKey, cancellationToken) is { } known && clock.GetUtcNow() - known.AtUtc < ListAge) return JsonSerializer.Deserialize<string[]>(known.Json) ?? [];
        using var doc = JsonDocument.Parse(await http.GetStringAsync("/api/v5/public/instruments?instType=SWAP", cancellationToken));
        string[] list =
        [
            .. doc.RootElement.GetProperty("data").EnumerateArray().Where(r => r.TryGetProperty("instCategory", out var c) && c.GetString() == Stocks && r.GetProperty("settleCcy").GetString() == "USDT")
                .Select(r => r.GetProperty("ctValCcy").GetString()!),
        ];
        await store.SaveAsync(ListKey, JsonSerializer.Serialize(list), clock.GetUtcNow(), cancellationToken);
        return list;
    }
}
