using System.Globalization;
using System.Text.Json;
using KryptoSteuer.Api.Exchanges;
using KryptoSteuer.Application;
using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;
using KryptoSteuer.Application.Prices;

namespace KryptoSteuer.Api.Market;

/// <summary>Referenzkurse der EZB seit 1999, damit Aktien und Rohstoffe in Euro stehen und sich der Anteil der Währung zeigen lässt. Dieselbe amtliche Datei wie für die Steuer, aber getrennt gespeichert.</summary>
public sealed class EcbDollar(IEcbRateSource ecb) : IMarketSource
{
    public string Id => "ecb";
    public string Provider => "Europäische Zentralbank";
    public string Website => "https://www.ecb.europa.eu/stats/policy_and_exchange_rates/euro_reference_exchange_rates/";
    public IReadOnlyList<string> Series => [MarketIds.UsdPerEur, .. Countries.EcbCurrencies.Select(StoryIds.PerEuro)];
    public TimeSpan MaxAge => TimeSpan.FromHours(6);

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken)
    {
        var from = lastKnown?.AddDays(-7) ?? DateOnly.MinValue;
        var csv = await ecb.FetchCsvAsync(cancellationToken);
        return Countries.EcbCurrencies.Append("USD").ToDictionary(c => c == "USD" ? MarketIds.UsdPerEur : StoryIds.PerEuro(c),
            c => (IReadOnlyList<SeriesPoint>)[.. EcbRates.Parse(csv, c).Where(r => r.Date >= from).Select(r => new SeriesPoint(r.Date, r.PerEur))]);
    }
}

/// <summary>Tagesschlüsse von Platin und Palladium aus den Terminkontrakten bei OKX. Es gibt sie erst seit Februar 2026; eine freie amtliche Tagesreihe fehlt.</summary>
public sealed class OkxContracts(HttpClient http) : IMarketSource
{
    private const int PageSize = 100, MaxPages = 40;
    private static readonly string[] Names = ["XPT", "XPD"];

    public string Id => "okx-metals";
    public string Provider => "OKX";
    public string Website => "https://www.okx.com/";
    public IReadOnlyList<string> Series => [.. Names.Select(MarketIds.Contract)];
    public TimeSpan MaxAge => TimeSpan.FromHours(6);

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken)
    {
        var result = new Dictionary<string, IReadOnlyList<SeriesPoint>>();
        foreach (var name in Names) result[MarketIds.Contract(name)] = await ReadAsync(name, lastKnown?.AddDays(-3) ?? DateOnly.MinValue, cancellationToken);
        return result;
    }

    private async Task<IReadOnlyList<SeriesPoint>> ReadAsync(string name, DateOnly from, CancellationToken cancellationToken)
    {
        var points = new List<SeriesPoint>();
        var older = "";
        for (var page = 0; page < MaxPages; page++)
        {
            using var doc = JsonDocument.Parse(await http.GetStringAsync($"/api/v5/market/history-candles?instId={name}-USDT-SWAP&bar=1Dutc&limit={PageSize}{older}", cancellationToken));
            var rows = doc.RootElement.GetProperty("data").EnumerateArray().Select(r => r.EnumerateArray().Select(c => c.GetString()!).ToArray()).ToArray();
            // Das letzte Feld sagt, ob der Tag abgeschlossen ist.
            points.AddRange(rows.Where(r => r[^1] == "1").Select(r => new SeriesPoint(DayOf(r[0]), decimal.Parse(r[4], NumberStyles.Float, CultureInfo.InvariantCulture))));
            if (rows.Length < PageSize || DayOf(rows[^1][0]) <= from) break;
            older = $"&after={rows[^1][0]}";
        }

        return [.. points.Where(p => p.Day >= from).OrderBy(p => p.Day)];
    }

    private static DateOnly DayOf(string milliseconds) => DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeMilliseconds(long.Parse(milliseconds, CultureInfo.InvariantCulture)).UtcDateTime);
}

/// <summary>
/// Laufende Kurse der Terminkontrakte bei OKX (öffentlich, ohne Anmeldung, ohne Angaben des Nutzers). Die Bedingungen erlauben die private Nutzung und verlangen, nur so
/// oft zu fragen wie nötig: höchstens alle 15 Sekunden und nur, solange eine Seite offen ist. Wer Edelmetall nach Gewicht eingetragen hat, fragt zusätzlich einmal am Tag für den Verlauf des Vermögens.
/// </summary>
public sealed class AssetLivePrices(IHttpClientFactory httpClients, ILivePriceSource coins, TimeProvider clock, ILogger<AssetLivePrices> logger)
{
    public const string ClientName = "market-okx";
    private static readonly TimeSpan Every = TimeSpan.FromSeconds(15), AfterFailure = TimeSpan.FromMinutes(1), Patience = TimeSpan.FromSeconds(2.5);

    /// <summary>Bei einer Störung gilt der letzte Stand so lange weiter.</summary>
    private static readonly TimeSpan MaxStale = TimeSpan.FromMinutes(5);

    private readonly SingleRun _run = new();
    private volatile State _state = new(null, null, false, new Dictionary<string, AssetQuotes.Quote>());

    private sealed record State(DateTimeOffset? CheckedAt, DateTimeOffset? At, bool Failed, IReadOnlyDictionary<string, AssetQuotes.Quote> Quotes);

    /// <param name="patience">So lange wartet der Aufrufer höchstens; dauert es länger, gilt der letzte Stand.</param>
    public async Task<LiveAssets> GetAsync(CancellationToken cancellationToken, TimeSpan? patience = null)
    {
        if (Due()) await SingleRun.WithinAsync(_run.Start(LoadAsync), patience ?? Patience, cancellationToken);
        var (state, now) = (_state, clock.GetUtcNow());
        if (state.At is not { } at || now - at > MaxStale) return LiveAssets.Empty;
        return new(at, AssetQuotes.Build(state.Quotes, (await coins.GetAsync(cancellationToken)).Of("USDT"), now));
    }

    private bool Due() => _state.CheckedAt is not { } last || clock.GetUtcNow() - last >= (_state.Failed ? AfterFailure : Every);

    private async Task LoadAsync()
    {
        if (!Due()) return;
        try
        {
            using var http = httpClients.CreateClient(ClientName);
            var quotes = AssetQuotes.Read(await http.GetStringAsync(AssetQuotes.Url));
            var now = clock.GetUtcNow();
            _state = new(now, now, false, quotes);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning("Laufende Kurse von OKX nicht abrufbar: {Message}", ex.Message);
            _state = _state with { CheckedAt = clock.GetUtcNow(), Failed = true };
        }
    }
}
