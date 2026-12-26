using System.Text.Json;
using KryptoSteuer.Api.Bitcoin;
using KryptoSteuer.Application.Charting;

namespace KryptoSteuer.Api.Charting;

/// <summary>Kerzen gegen USDT von den öffentlichen Marktdaten von Binance, ohne Anmeldung: <c>GET /api/v3/klines</c>.</summary>
public sealed class BinanceCandles(HttpClient http, TimeProvider clock) : ICandleSource
{
    private const int PageSize = 1000;

    public async Task<IReadOnlyList<Candle>> GetAsync(string symbol, Timeframe timeframe, DateTimeOffset from, CancellationToken cancellationToken)
    {
        var result = new List<Candle>();
        while (from <= clock.GetUtcNow())
        {
            using var doc = JsonDocument.Parse(await http.GetStringAsync($"/api/v3/klines?symbol={symbol}USDT&interval={timeframe.Id}&startTime={from.ToUnixTimeMilliseconds()}&limit={PageSize}", cancellationToken));
            var page = doc.RootElement.EnumerateArray().Select(row =>
            {
                double D(int i) => (double)BitcoinJson.Number(row[i]);
                return new Candle(DateTimeOffset.FromUnixTimeMilliseconds(row[0].GetInt64()), D(1), D(2), D(3), D(4), D(5));
            }).ToArray();
            result.AddRange(page);
            if (page.Length < PageSize) break;
            from = page[^1].At + TimeSpan.FromMilliseconds(1);
        }

        return result;
    }
}
