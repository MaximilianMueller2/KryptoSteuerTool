using System.Globalization;
using System.Text.Json;
using KryptoSteuer.Application.Exchanges;

namespace KryptoSteuer.Importers.Bitget;

/// <summary>
/// Ruft die aktuellen Kontostände aller Wallets ab (Spot, Futures, Earn, Funding bzw. Unified + Funding) und summiert sie je Coin.
/// Fällt ein Endpunkt aus, wird kein Teilergebnis geliefert, damit fehlende Wallets keine falschen Abweichungen erzeugen.
/// </summary>
public static class BitgetBalances
{
    private static readonly string[] FuturesProductTypes = ["USDT-FUTURES", "COIN-FUTURES", "USDC-FUTURES"];

    public static async Task<ExchangeStanding> FetchAsync(
        IBitgetClient client, BitgetAccountType type, CancellationToken cancellationToken)
    {
        var totals = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        var open = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);

        void Add(JsonElement item, string coinProp, params string[] amountProps)
        {
            var coin = Str(item, coinProp);
            if (string.IsNullOrEmpty(coin)) return;
            var sum = amountProps.Sum(p => Dec(item, p));
            totals[coin] = totals.GetValueOrDefault(coin) + sum;
        }

        if (type == BitgetAccountType.Classic)
        {
            foreach (var a in (await client.GetAsync("/api/v2/spot/account/assets", [], cancellationToken)).EnumerateArray())
                Add(a, "coin", "available", "frozen", "locked");

            foreach (var productType in FuturesProductTypes)
            {
                var data = await client.GetAsync("/api/v2/mix/account/accounts", [new("productType", productType)], cancellationToken);
                foreach (var a in data.EnumerateArray())
                {
                    if (Str(a, "marginCoin") is not { Length: > 0 } coin) continue;
                    var result = Known(a, "unrealizedPL") ?? Dec(a, "crossedUnrealizedPL") + Dec(a, "isolatedUnrealizedPL");
                    // „available“ lässt die Sicherheiten einzeln besicherter Positionen aus; das Geld gehört aber weiter zum Konto.
                    var wallet = Known(a, "accountEquity") is { } equity ? equity - result : Dec(a, "available") + Dec(a, "locked") + Dec(a, "isolatedMargin");
                    totals[coin] = totals.GetValueOrDefault(coin) + wallet;
                    if (result != 0) open[coin] = open.GetValueOrDefault(coin) + result;
                }
            }

            foreach (var a in (await client.GetAsync("/api/v2/earn/account/assets", [], cancellationToken)).EnumerateArray())
                Add(a, "coin", "amount");

            foreach (var a in (await client.GetAsync("/api/v2/account/funding-assets", [], cancellationToken)).EnumerateArray())
                Add(a, "coin", "available", "frozen");
        }
        else
        {
            var unified = await client.GetAsync("/api/v3/account/assets", [], cancellationToken);
            if (unified.TryGetProperty("assets", out var assets))
                foreach (var a in assets.EnumerateArray())
                    Add(a, "coin", "balance");

            // Das Konto nennt nur die Summe in Dollar; je Coin steht das offene Ergebnis bei den Positionen.
            if (Dec(unified, "unrealisedPnl") != 0)
                foreach (var category in FuturesProductTypes)
                {
                    var data = await client.GetAsync("/api/v3/position/current-position", [new("category", category)], cancellationToken);
                    if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("list", out var positions) || positions.ValueKind != JsonValueKind.Array) continue;
                    foreach (var p in positions.EnumerateArray())
                        if (Str(p, "marginCoin") is { Length: > 0 } coin && Dec(p, "unrealisedPnl") is not 0m and var result) open[coin] = open.GetValueOrDefault(coin) + result;
                }

            foreach (var a in (await client.GetAsync("/api/v3/account/funding-assets", [], cancellationToken)).EnumerateArray())
                Add(a, "coin", "balance");
        }

        return new ExchangeStanding(totals, open);
    }

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) ? (v.ValueKind == JsonValueKind.String ? v.GetString() : v.ToString()) : null;

    private static decimal Dec(JsonElement e, string name) => Known(e, name) ?? 0m;

    private static decimal? Known(JsonElement e, string name) =>
        decimal.TryParse(Str(e, name), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;
}
