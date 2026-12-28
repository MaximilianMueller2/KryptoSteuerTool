using System.Globalization;
using System.Text.Json;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Charting;
using KryptoSteuer.Application.Market;
using KryptoSteuer.Application.Secrets;
using KryptoSteuer.Application.Social;
using KryptoSteuer.Domain.Ledger;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace KryptoSteuer.Application.Ai;

/// <param name="Model">Leer: das empfohlene Modell des Anbieters.</param>
/// <param name="Posts">Beiträge von X mitgeben.</param>
public sealed record AiOrder(string Provider, string? Model, bool Posts);

/// <summary>Führt eine Analyse im Hintergrund aus, weil sie Minuten dauern kann. Es läuft immer nur eine, denn jede kostet Geld.</summary>
public abstract class AiJob(IServiceScopeFactory scopes, ILogger logger)
{
    private readonly Lock _lock = new();
    private Task _running = Task.CompletedTask;
    private string? _error;

    internal (bool Running, string? Error) State
    {
        get { lock (_lock) return (!_running.IsCompleted, _error); }
    }

    /// <returns><c>false</c>, wenn schon eine Analyse läuft.</returns>
    protected bool Start(Func<IServiceProvider, Task> work)
    {
        lock (_lock)
        {
            if (!_running.IsCompleted) return false;
            _error = null;
            _running = Task.Run(() => RunAsync(work));
            return true;
        }
    }

    internal void Clear()
    {
        lock (_lock) _error = null;
    }

    private async Task RunAsync(Func<IServiceProvider, Task> work)
    {
        string? error = null;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await work(scope.ServiceProvider);
        }
        catch (AiException ex)
        {
            logger.LogWarning("KI-Analyse ohne Ergebnis: {Grund} ({Art})", ex.Message, ex.InnerException?.GetType().Name);
            error = ex.Message + (ex.CostUsd > 0 ? $" Verbraucht wurden etwa {ex.CostUsd.Value.ToString("0.00", CultureInfo.GetCultureInfo("de-DE"))} $." : "");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "KI-Analyse fehlgeschlagen");
            error = "Die Analyse ist fehlgeschlagen. Einzelheiten stehen im Protokoll des Backends.";
        }

        lock (_lock) _error = error;
    }
}

public sealed class AiRunner(IServiceScopeFactory scopes, ILogger<AiRunner> logger) : AiJob(scopes, logger)
{
    /// <returns><c>false</c>, wenn schon eine Analyse läuft.</returns>
    public bool Start(AiOrder order) => Start(services => services.GetRequiredService<AiService>().AnalyzeAsync(order, CancellationToken.None));
}

/// <summary>Prüfung und Korrektur der Prognose durch eine KI mit dem eigenen Schlüssel des Nutzers. Läuft nur auf ausdrücklichen Wunsch und erhält nur öffentliche Daten.</summary>
public sealed class AiService(
    IAiStore store, IServiceKeyStore keys, IEnumerable<IAiAnalyst> analysts, ISecretProtector protector, ForecastService forecast, ForecastRefresher forecasts, MarketService market, BitcoinService bitcoin, ChartService charts,
    SocialService social, AiRunner runner, AiBlendCache blends, TimeProvider clock, ILogger<AiService> logger)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Mit der Analyse gespeichert, damit die Rechnung der App von damals erhalten bleibt. Ältere Analysen kennen nur die ersten beiden Angaben.</summary>
    private sealed record Stored(
        AiReport Report, AiBase Base, IReadOnlyList<AiRange>? App = null, string? Provider = null, AiUsage? Usage = null, IReadOnlyList<AiSource>? Sources = null, IReadOnlyList<string>? Queries = null, int Posts = 0);

    public IAiAnalyst? Analyst(string provider) => analysts.SingleOrDefault(a => a.Id == provider);

    public async Task<AiView> GetAsync(CancellationToken cancellationToken)
    {
        // Erst der Zustand, dann die Liste: So fehlt eine gerade fertige Analyse höchstens in einer Antwort, die noch „läuft“ sagt.
        var (running, error) = runner.State;
        var names = await keys.NamesAsync(cancellationToken);
        var analyses = await AnalysesAsync(cancellationToken);
        return new(await ProvidersAsync(cancellationToken), names.Contains(SocialService.KeyName) ? (await social.ForAiAsync(cancellationToken)).Count : null, running, error, analyses, Records(analyses),
            (await store.SettingsAsync(cancellationToken))?.Renewal ?? AiRenewal.Off);
    }

    public async Task<IReadOnlyList<AiProviderView>> ProvidersAsync(CancellationToken cancellationToken)
    {
        var names = await keys.NamesAsync(cancellationToken);
        return [.. analysts.Select(a => new AiProviderView(a.Id, a.Name, names.Contains(KeyName(a))))];
    }

    /// <summary>Stellt eine Frage mit dem hinterlegten Schlüssel.</summary>
    /// <param name="model">Leer: das empfohlene Modell.</param>
    internal async Task<AiReply> AskAsync(IAiAnalyst analyst, string? model, string instructions, string input, string schema, CancellationToken cancellationToken)
    {
        var key = await KeyAsync(analyst, cancellationToken);
        return await analyst.AskAsync(new(key, string.IsNullOrWhiteSpace(model) ? (await analyst.ModelsAsync(key, cancellationToken))[0].Id : model, instructions, input, schema), cancellationToken);
    }

    public async Task<bool> HasKeyAsync(IAiAnalyst analyst, CancellationToken cancellationToken) => (await keys.NamesAsync(cancellationToken)).Contains(KeyName(analyst));

    public async Task SaveKeyAsync(IAiAnalyst analyst, string apiKey, CancellationToken cancellationToken)
    {
        await analyst.ModelsAsync(apiKey, cancellationToken);
        await keys.SaveAsync(KeyName(analyst), protector.Protect(apiKey), clock.GetUtcNow(), cancellationToken);
        runner.Clear();
    }

    public Task DeleteKeyAsync(IAiAnalyst analyst, CancellationToken cancellationToken) => keys.SaveAsync(KeyName(analyst), null, clock.GetUtcNow(), cancellationToken);

    public async Task<IReadOnlyList<AiModel>> ModelsAsync(IAiAnalyst analyst, CancellationToken cancellationToken) => await analyst.ModelsAsync(await KeyAsync(analyst, cancellationToken), cancellationToken);

    /// <summary>Text, der an die KI ginge; <c>null</c> ohne genügend Kurse.</summary>
    public async Task<string?> InputAsync(string provider, bool posts, CancellationToken cancellationToken) => (await CollectAsync(provider, posts, cancellationToken))?.Input;

    /// <summary>Legt fest, wann und womit die App von selbst erneuert.</summary>
    public async Task SaveRenewalAsync(AiRenewal renewal, AiOrder order, CancellationToken cancellationToken) => await store.SaveSettingsAsync(new()
    {
        Renewal = renewal, Provider = order.Provider, Model = string.IsNullOrWhiteSpace(order.Model) ? null : order.Model, Posts = order.Posts, TriedAtUtc = (await store.SettingsAsync(cancellationToken))?.TriedAtUtc,
    }, cancellationToken);

    /// <summary>Erneuert wird mit der Auswahl der letzten Analyse, die jemand selbst gestartet hat.</summary>
    public async Task RememberAsync(AiOrder order, CancellationToken cancellationToken)
    {
        if (await store.SettingsAsync(cancellationToken) is { Renewal: not AiRenewal.Off } known) await SaveRenewalAsync(known.Renewal, order, cancellationToken);
    }

    /// <summary>Startet eine Analyse, wenn die Einstellung es erlaubt und eine fällig ist.</summary>
    public async Task<bool> RenewAsync(CancellationToken cancellationToken)
    {
        if (await store.SettingsAsync(cancellationToken) is not { Renewal: not AiRenewal.Off } settings || Analyst(settings.Provider) is not { } analyst || !await HasKeyAsync(analyst, cancellationToken)) return false;
        if (await forecasts.GetAsync(ForecastService.Coins[0], cancellationToken) is not { } view) return false;
        var now = clock.GetUtcNow();
        var latest = await LatestAsync(view, now, cancellationToken);
        if (!AiBlend.IsDue(settings, latest is { } l ? (l.State, l.Analysis.CreatedAtUtc) : null, now) || !runner.Start(new(settings.Provider, settings.Model, settings.Posts))) return false;
        settings.TriedAtUtc = now;
        await store.SaveSettingsAsync(settings, cancellationToken);
        return true;
    }

    /// <summary>Stand der jüngsten Analyse und, solange sie zählt, die Rechnung der App mit ihrer Korrektur.</summary>
    public async Task<ForecastView> BlendAsync(ForecastView view, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        if (await LatestAsync(view, now, cancellationToken) is not var (a, state, weight)) return view;
        var model = weight > 0 && view.Outlook.Corrected is { } correct ? blends.Get(view.Outlook, a.Id, now, () => correct(AiBlend.Correction(a, weight, now))) : null;
        return view with { Ai = new(a.Id, a.Provider, a.CreatedAtUtc, state, weight, AiBlend.EndsAt(a), AiBlend.ValidUntil(a) is null ? null : a.Report.ValidReason, model) };
    }

    private async Task<(AiAnalysisView Analysis, AiFreshness State, double Weight)?> LatestAsync(ForecastView view, DateTimeOffset now, CancellationToken cancellationToken)
    {
        AiAnalysisView[] all = [.. (await store.ListAsync(cancellationToken)).Select(a => View(a, view))];
        if (all.FirstOrDefault(a => a.Report.Ranges is { Count: > 0 } && a.AppRanges.Count > 0) is not { } latest) return null;
        var (state, weight) = AiBlend.Judge(latest, Records(all).SingleOrDefault(r => r.Provider == latest.Provider), view.Outlook.Price, now);
        return (latest, state, weight);
    }

    internal async Task AnalyzeAsync(AiOrder order, CancellationToken cancellationToken)
    {
        var analyst = Analyst(order.Provider) ?? throw new AiException("Diesen Anbieter kennt die App nicht.");
        // Fällt X aus, geht mit, was gespeichert ist.
        if (order.Posts) await social.RefreshAsync(cancellationToken);
        var data = await CollectAsync(order.Provider, order.Posts, cancellationToken) ?? throw new AiException("Es sind noch nicht genug Kurse gespeichert. Öffne zuerst die Prognose.");
        var reply = await AskAsync(analyst, order.Model, AiPrompt.Instructions, data.Input, AiPrompt.Schema, cancellationToken);
        var outlook = data.View.Outlook;
        var app = AiPrompt.Ranges(outlook);
        var report = AiPrompt.Read(reply, app, data.Posts.Select(p => p.Url));
        var h = outlook.Models[0].Horizons.Single(x => x.Days == AiPrompt.Days);
        var stored = new Stored(report, new(h.RiseShare, 1 - h.RiseShare - h.FallShare, h.FallShare), app, analyst.Id, reply.Usage, [.. reply.Sources.Where(s => AiPrompt.IsWeb(s.Url)).Take(20)], reply.Queries, data.Posts.Count);
        await store.AddAsync(new AiAnalysis
        {
            CreatedAtUtc = clock.GetUtcNow(), Model = reply.Model, Day = outlook.Day, Price = outlook.Price, CostUsd = reply.CostUsd, Report = JsonSerializer.Serialize(stored, Json),
        }, cancellationToken);
    }

    private static string KeyName(IAiAnalyst analyst) => analyst.Id == "claude" ? "anthropic" : analyst.Id;

    private async Task<string> KeyAsync(IAiAnalyst analyst, CancellationToken cancellationToken)
    {
        var encrypted = await keys.EncryptedAsync(KeyName(analyst), cancellationToken) ?? throw new AiException($"Für {analyst.Name} ist kein Schlüssel hinterlegt.");
        try
        {
            return protector.Unprotect(encrypted);
        }
        catch (System.Security.Cryptography.CryptographicException ex)
        {
            throw new AiException("Der gespeicherte Schlüssel lässt sich nicht mehr entschlüsseln. Bitte trage ihn neu ein.", inner: ex);
        }
    }

    private sealed record Collected(string Input, ForecastView View, IReadOnlyList<PostView> Posts);

    private async Task<Collected?> CollectAsync(string provider, bool withPosts, CancellationToken cancellationToken)
    {
        if (await forecast.GetAsync(ForecastService.Coins[0], cancellationToken) is not { } view) return null;
        var liquidations = await OrNothingAsync<LiquidationView?>(() => bitcoin.GetLiquidationsAsync(cancellationToken), null, "Liquidationsbereiche", cancellationToken);
        var chart = await OrNothingAsync(() => charts.SummaryAsync("BTC", cancellationToken), [], "Chartanalyse", cancellationToken);
        var posts = withPosts ? await social.ForAiAsync(cancellationToken) : [];
        var record = Records(await AnalysesAsync(cancellationToken)).SingleOrDefault(r => r.Provider == provider);
        return new(AiPrompt.Input(view, await market.GetAsync(cancellationToken), liquidations, chart, posts, record), view, posts);
    }

    private async Task<T> OrNothingAsync<T>(Func<Task<T>> load, T nothing, string what, CancellationToken cancellationToken)
    {
        try
        {
            return await load();
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning(ex, "KI-Analyse ohne {Teil}", what);
            return nothing;
        }
    }

    private async Task<IReadOnlyList<AiAnalysisView>> AnalysesAsync(CancellationToken cancellationToken)
    {
        var list = await store.ListAsync(cancellationToken);
        var view = list.Count == 0 ? null : await forecasts.GetAsync(ForecastService.Coins[0], cancellationToken);
        return [.. list.Select(a => View(a, view))];
    }

    private static AiAnalysisView View(AiAnalysis a, ForecastView? forecast)
    {
        var s = JsonSerializer.Deserialize<Stored>(a.Report, Json)!;
        double? After(int days) => forecast is not null && a.Day.AddDays(days).DayNumber - forecast.Start.DayNumber is >= 0 and var i && i < forecast.Closes.Count ? forecast.Closes[i] : null;
        AiOutcome? outcome = null;
        if (After(AiPrompt.Days) is { } last)
        {
            var change = (last / a.Price - 1) * 100;
            outcome = new(AiPrompt.DirectionOf(change), change);
        }

        var app = s.App ?? [];
        var checks = (s.Report.Ranges ?? []).Select(r => After(r.Days) is { } price && app.SingleOrDefault(x => x.Days == r.Days) is { } b ? new AiCheck(r.Days, price, Inside(r, price), Inside(b, price)) : null).OfType<AiCheck>();
        return new(a.Id, a.CreatedAtUtc, s.Provider ?? "claude", a.Model, a.Day, a.Price, a.CostUsd, s.Usage, s.Report, s.Base, app, [.. checks], outcome, s.Sources ?? [], s.Queries ?? [], s.Posts);

        static bool Inside(AiRange r, double price) => price >= r.Low && price <= r.High;
    }

    /// <summary>Wer lag näher: die KI oder die App?</summary>
    internal static IReadOnlyList<AiRecord> Records(IReadOnlyList<AiAnalysisView> analyses) =>
        [.. analyses.SelectMany(a => a.Checks.Select(c => (a.Provider, Check: c, Ai: Error(a.Report.Ranges!, c), App: Error(a.AppRanges, c)))).GroupBy(x => x.Provider)
            .Select(g => new AiRecord(g.Key, g.Count(), g.Count(x => x.Check.AiInside), g.Count(x => x.Check.AppInside), g.Average(x => x.Ai), g.Average(x => x.App)))];

    private static double Error(IReadOnlyList<AiRange> ranges, AiCheck c) => Math.Abs(ranges.Single(r => r.Days == c.Days).Middle / c.Price - 1);
}
