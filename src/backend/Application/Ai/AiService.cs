using System.Text.Json;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Charting;
using KryptoSteuer.Application.Market;
using KryptoSteuer.Application.Secrets;
using KryptoSteuer.Domain.Ledger;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace KryptoSteuer.Application.Ai;

/// <summary>Führt eine Analyse im Hintergrund aus, weil sie Minuten dauern kann. Es läuft immer nur eine, denn jede kostet Geld.</summary>
public sealed class AiRunner(IServiceScopeFactory scopes, ILogger<AiRunner> logger)
{
    private readonly Lock _lock = new();
    private Task _running = Task.CompletedTask;
    private string? _error;

    internal (bool Running, string? Error) State
    {
        get { lock (_lock) return (!_running.IsCompleted, _error); }
    }

    /// <returns><c>false</c>, wenn schon eine Analyse läuft.</returns>
    public bool Start()
    {
        lock (_lock)
        {
            if (!_running.IsCompleted) return false;
            _error = null;
            _running = Task.Run(RunAsync);
            return true;
        }
    }

    internal void Clear()
    {
        lock (_lock) _error = null;
    }

    private async Task RunAsync()
    {
        string? error = null;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<AiService>().AnalyzeAsync(CancellationToken.None);
        }
        catch (AiException ex)
        {
            logger.LogWarning("KI-Analyse ohne Ergebnis: {Grund} ({Art})", ex.Message, ex.InnerException?.GetType().Name);
            error = ex.Message + (ex.Usage.CostUsd > 0 ? $" Verbraucht wurden etwa {ex.Usage.CostUsd.ToString("0.00", System.Globalization.CultureInfo.GetCultureInfo("de-DE"))} $." : "");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "KI-Analyse fehlgeschlagen");
            error = "Die Analyse ist fehlgeschlagen. Einzelheiten stehen im Protokoll des Backends.";
        }

        lock (_lock) _error = error;
    }
}

/// <summary>Marktanalyse durch eine KI mit dem eigenen Schlüssel des Nutzers. Läuft nur auf ausdrücklichen Wunsch und erhält nur öffentliche Marktdaten.</summary>
public sealed class AiService(
    IAiStore store, IAiAnalyst analyst, ISecretProtector protector, ForecastService forecast, MarketService market, BitcoinService bitcoin, ChartService charts, AiRunner runner, TimeProvider clock,
    ILogger<AiService> logger)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Mit der Analyse gespeichert, damit die Grundwahrscheinlichkeit von damals erhalten bleibt.</summary>
    private sealed record Stored(AiReport Report, AiBase Base);

    public async Task<AiView> GetAsync(CancellationToken cancellationToken)
    {
        // Erst der Zustand, dann die Liste: So fehlt eine gerade fertige Analyse höchstens in einer Antwort, die noch „läuft“ sagt.
        var (running, error) = runner.State;
        var hasKey = await store.EncryptedKeyAsync(cancellationToken) is not null;
        var analyses = await store.ListAsync(cancellationToken);
        var view = analyses.Count == 0 ? null : await forecast.GetAsync(cancellationToken);
        return new(hasKey, running, error, [.. analyses.Select(a => View(a, view))]);
    }

    public async Task SaveKeyAsync(string apiKey, CancellationToken cancellationToken)
    {
        await analyst.CheckAsync(apiKey, cancellationToken);
        await store.SaveKeyAsync(protector.Protect(apiKey), clock.GetUtcNow(), cancellationToken);
        runner.Clear();
    }

    public Task DeleteKeyAsync(CancellationToken cancellationToken) => store.SaveKeyAsync(null, clock.GetUtcNow(), cancellationToken);

    /// <summary>Text, der an die KI ginge; <c>null</c> ohne genügend Kurse.</summary>
    public async Task<string?> InputAsync(CancellationToken cancellationToken) => (await CollectAsync(cancellationToken))?.Input;

    internal async Task AnalyzeAsync(CancellationToken cancellationToken)
    {
        var encrypted = await store.EncryptedKeyAsync(cancellationToken) ?? throw new AiException("Es ist kein Schlüssel hinterlegt.");
        string key;
        try
        {
            key = protector.Unprotect(encrypted);
        }
        catch (System.Security.Cryptography.CryptographicException ex)
        {
            throw new AiException("Der gespeicherte Schlüssel lässt sich nicht mehr entschlüsseln. Bitte trage ihn neu ein.", inner: ex);
        }

        var (input, view) = await CollectAsync(cancellationToken) ?? throw new AiException("Es sind noch nicht genug Kurse gespeichert. Öffne zuerst die Prognose.");
        var reply = await analyst.AskAsync(key, AiPrompt.Instructions, input, AiPrompt.Schema, cancellationToken);
        var report = AiPrompt.Read(reply);
        var h = view.Outlook.Walk.Horizons.Single(x => x.Days == AiPrompt.Days);
        await store.AddAsync(new AiAnalysis
        {
            CreatedAtUtc = clock.GetUtcNow(), Model = reply.Model, Day = view.Outlook.Day, Price = view.Outlook.Price, CostUsd = reply.Usage.CostUsd,
            Report = JsonSerializer.Serialize(new Stored(report, new(h.RiseShare, 1 - h.RiseShare - h.FallShare, h.FallShare)), Json),
        }, cancellationToken);
    }

    private async Task<(string Input, ForecastView View)?> CollectAsync(CancellationToken cancellationToken)
    {
        if (await forecast.GetAsync(cancellationToken) is not { } view) return null;
        LiquidationView? liquidations = null;
        try
        {
            liquidations = await bitcoin.GetLiquidationsAsync(cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning(ex, "KI-Analyse ohne Liquidationsbereiche");
        }

        IReadOnlyList<ChartSummary> chart = [];
        try
        {
            chart = await charts.SummaryAsync("BTC", cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning(ex, "KI-Analyse ohne Chartanalyse");
        }

        return (AiPrompt.Input(view, await market.GetAsync(cancellationToken), liquidations, chart), view);
    }

    private static AiAnalysisView View(AiAnalysis a, ForecastView? forecast)
    {
        var stored = JsonSerializer.Deserialize<Stored>(a.Report, Json)!;
        AiOutcome? outcome = null;
        if (forecast is not null && a.Day.AddDays(AiPrompt.Days).DayNumber - forecast.Start.DayNumber is >= 0 and var i && i < forecast.Closes.Count)
        {
            var change = (forecast.Closes[i] / a.Price - 1) * 100;
            outcome = new(AiPrompt.DirectionOf(change), change);
        }

        return new(a.Id, a.CreatedAtUtc, a.Model, a.Day, a.Price, a.CostUsd, stored.Report, stored.Base, outcome);
    }
}
