using System.Globalization;
using System.Text.Json;
using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Equities;
using KryptoSteuer.Application.Secrets;
using KryptoSteuer.Application.Social;
using KryptoSteuer.Domain.Ledger;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using AssetClass = KryptoSteuer.Application.Assets.AssetClass;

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
    private object? _about;

    /// <summary><c>About</c> nennt, worum es in der laufenden oder letzten Analyse geht.</summary>
    internal (bool Running, string? Error, object? About) State
    {
        get { lock (_lock) return (!_running.IsCompleted, _error, _about); }
    }

    /// <returns><c>false</c>, wenn schon eine Analyse läuft.</returns>
    protected bool Start(Func<IServiceProvider, Task> work, object? about = null)
    {
        lock (_lock)
        {
            if (!_running.IsCompleted) return false;
            (_error, _about) = (null, about);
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
    public bool Start(AiTarget target, AiOrder order) => Start(services => services.GetRequiredService<AiService>().AnalyzeAsync(target, order, CancellationToken.None), target);
}

/// <summary>Prüfung und Korrektur der Prognose durch eine KI mit dem eigenen Schlüssel des Nutzers. Läuft nur auf ausdrücklichen Wunsch und erhält nur öffentliche Daten.</summary>
public sealed class AiService(
    IAiStore store, IServiceKeyStore keys, IEnumerable<IAiAnalyst> analysts, IEnumerable<IAiSubject> subjects, ISecretProtector protector, SocialService social, AiRunner runner, AiBlendCache blends, EquityService equities,
    TimeProvider clock)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Mit der Analyse gespeichert, damit die Rechnung der App von damals erhalten bleibt. Ältere Analysen kennen nur die ersten beiden Angaben.</summary>
    private sealed record Stored(
        AiReport Report, AiBase? Base, IReadOnlyList<AiRange>? App = null, string? Provider = null, AiUsage? Usage = null, IReadOnlyList<AiSource>? Sources = null, IReadOnlyList<string>? Queries = null, int Posts = 0);

    /// <summary>Bis #171 konnte die App auch Claude fragen. Analysen von damals bleiben lesbar, ein Schlüssel von damals lässt sich entfernen.</summary>
    private const string Retired = "claude", RetiredKey = "anthropic";

    public IAiAnalyst? Analyst(string provider) => analysts.SingleOrDefault(a => a.Id == provider);

    private IAiSubject SubjectOf(AiKind kind) => subjects.Single(s => s.Covers(kind));

    /// <summary>Wert zu den Angaben in einer Adresse; ohne beides Bitcoin, <c>null</c>, wenn die KI ihn nicht prüft.</summary>
    public async Task<AiTarget?> FindAsync(string? kind, string? id, CancellationToken cancellationToken) =>
        AiTarget.Of(kind, id) ?? (kind == EquitySubject.Kind && id is not null && await equities.FindAsync(id, cancellationToken) is { } equity ? new(AiKind.Equities, equity.Id, equity.Name) : null);

    public async Task<AiView> GetAsync(AiTarget target, CancellationToken cancellationToken)
    {
        // Erst der Zustand, dann die Liste: So fehlt eine gerade fertige Analyse höchstens in einer Antwort, die noch „läuft“ sagt.
        var (running, error, about) = runner.State;
        var own = target.Equals(about);
        var names = await keys.NamesAsync(cancellationToken);
        var analyses = await AnalysesAsync(target.Group, cancellationToken);
        return new(await ProvidersAsync(cancellationToken), SubjectOf(target.Group).TakesPosts && names.Contains(SocialService.KeyName) ? (await social.ForAiAsync(cancellationToken)).Count : null,
            running && own, running && !own ? (about as AiTarget)?.Name : null, own ? error : null, [.. analyses.Where(a => a.Asset == target.Id)], Records(analyses),
            (await store.SettingsAsync(target, cancellationToken))?.Renewal ?? AiRenewal.Off);
    }

    public async Task<IReadOnlyList<AiProviderView>> ProvidersAsync(CancellationToken cancellationToken)
    {
        var names = await keys.NamesAsync(cancellationToken);
        List<AiProviderView> list = [.. analysts.Select(a => new AiProviderView(a.Id, a.Name, names.Contains(a.Id)))];
        if (names.Contains(RetiredKey)) list.Add(new(Retired, "Claude", true, true));
        return list;
    }

    /// <summary>Die KI, mit der die ganze App arbeitet; <c>null</c>, solange sie nicht eingeschaltet ist.</summary>
    public async Task<IAiAnalyst?> ActiveAsync(CancellationToken cancellationToken)
    {
        var names = await keys.NamesAsync(cancellationToken);
        return analysts.FirstOrDefault(a => names.Contains(a.Id));
    }

    /// <summary>Stellt eine Frage mit dem hinterlegten Schlüssel.</summary>
    /// <param name="model">Leer: das empfohlene Modell.</param>
    internal async Task<AiReply> AskAsync(IAiAnalyst analyst, string? model, string instructions, string input, string schema, CancellationToken cancellationToken, bool search = true)
    {
        var key = await KeyAsync(analyst, cancellationToken);
        return await analyst.AskAsync(new(key, string.IsNullOrWhiteSpace(model) ? (await analyst.ModelsAsync(key, cancellationToken))[0].Id : model, instructions, input, schema, search), cancellationToken);
    }

    public async Task<bool> HasKeyAsync(IAiAnalyst analyst, CancellationToken cancellationToken) => (await keys.NamesAsync(cancellationToken)).Contains(analyst.Id);

    public async Task SaveKeyAsync(IAiAnalyst analyst, string apiKey, CancellationToken cancellationToken)
    {
        await analyst.ModelsAsync(apiKey, cancellationToken);
        await keys.SaveAsync(analyst.Id, protector.Protect(apiKey), clock.GetUtcNow(), cancellationToken);
        runner.Clear();
    }

    /// <returns><c>false</c>, wenn die App den Anbieter nie kannte.</returns>
    public async Task<bool> DeleteKeyAsync(string provider, CancellationToken cancellationToken)
    {
        if ((provider == Retired ? RetiredKey : Analyst(provider)?.Id) is not { } name) return false;
        await keys.SaveAsync(name, null, clock.GetUtcNow(), cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<AiModel>> ModelsAsync(IAiAnalyst analyst, CancellationToken cancellationToken) => await analyst.ModelsAsync(await KeyAsync(analyst, cancellationToken), cancellationToken);

    /// <summary>Auftrag und Text, die an die KI gingen; <c>null</c>, solange es nichts zu prüfen gibt.</summary>
    public async Task<AiCase?> InputAsync(AiTarget target, string provider, bool posts, CancellationToken cancellationToken) => (await CollectAsync(target, provider, posts, cancellationToken)).Case;

    /// <summary>Legt fest, wann und womit die App einen Wert von selbst erneuert.</summary>
    public async Task SaveRenewalAsync(AiTarget target, AiRenewal renewal, AiOrder order, CancellationToken cancellationToken) => await store.SaveSettingsAsync(new()
    {
        Kind = target.Kind, Asset = target.Id, Renewal = renewal, Provider = order.Provider, Model = string.IsNullOrWhiteSpace(order.Model) ? null : order.Model, Posts = order.Posts,
        TriedAtUtc = (await store.SettingsAsync(target, cancellationToken))?.TriedAtUtc,
    }, cancellationToken);

    /// <summary>Erneuert wird mit der Auswahl der letzten Analyse, die jemand selbst gestartet hat; der Anbieter ist immer der heutige.</summary>
    public async Task RememberAsync(AiTarget target, AiOrder order, CancellationToken cancellationToken)
    {
        if (await store.SettingsAsync(target, cancellationToken) is { Renewal: not AiRenewal.Off } known) await SaveRenewalAsync(target, known.Renewal, order, cancellationToken);
    }

    /// <summary>Startet eine Analyse, wenn die Einstellung dieses Werts es erlaubt und eine fällig ist.</summary>
    public async Task<bool> RenewAsync(AiTarget target, CancellationToken cancellationToken)
    {
        if (await store.SettingsAsync(target, cancellationToken) is not { Renewal: not AiRenewal.Off } settings || await ActiveAsync(cancellationToken) is not { } analyst) return false;
        if (await SubjectOf(target.Group).QuoteAsync(target.Id, cancellationToken) is not { } quote) return false;
        var now = clock.GetUtcNow();
        var latest = await LatestAsync(target, quote, now, cancellationToken);
        if (!AiBlend.IsDue(settings, latest is { } l ? (l.State, l.Analysis.CreatedAtUtc) : null, now) || !runner.Start(target, new(analyst.Id, analyst.Id == settings.Provider ? settings.Model : null, settings.Posts))) return false;
        settings.TriedAtUtc = now;
        await store.SaveSettingsAsync(settings, cancellationToken);
        return true;
    }

    /// <summary>Stand der jüngsten Analyse und, solange sie zählt, die Rechnung der App mit ihrer Korrektur.</summary>
    public async Task<ForecastView> BlendAsync(ForecastView view, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        if (await LatestAsync(AiTarget.Bitcoin, BitcoinSubject.QuoteOf(view), now, cancellationToken) is not var (a, state, weight)) return view;
        return view with { Ai = StateOf(a, state, weight) with { Model = weight > 0 && view.Outlook.Corrected is { } correct ? blends.Get(view.Outlook, a.Id, now, () => correct(AiBlend.Correction(a, weight, now))) : null } };
    }

    /// <summary>Dasselbe für einen Aktienmarkt oder Rohstoff.</summary>
    public async Task<AssetOutlookView> BlendAsync(AssetClass kind, AssetOutlookView view, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        if (await LatestAsync(new(AiTarget.KindOf(kind), view.Id, view.Name), AssetSubject.QuoteOf(view), now, cancellationToken) is not var (a, state, weight)) return view;
        return view with { Ai = StateOf(a, state, weight) with { Horizons = weight > 0 ? AiBlend.Horizons(view.Outlook, a, weight, now) : null } };
    }

    /// <summary>Dasselbe für eine einzelne Aktie.</summary>
    public async Task<EquitySheet> BlendAsync(EquitySheet sheet, CancellationToken cancellationToken)
    {
        var (now, target) = (clock.GetUtcNow(), new AiTarget(AiKind.Equities, sheet.Card.Id, sheet.Card.Name));
        if (sheet.Forecast is not { } forecast || await SubjectOf(target.Group).QuoteAsync(target.Id, cancellationToken) is not { } quote || await LatestAsync(target, quote, now, cancellationToken) is not var (a, state, weight)) return sheet;
        return sheet with { Ai = StateOf(a, state, weight) with { Stock = weight > 0 ? AiBlend.Stock(forecast, a, weight, now) : null } };
    }

    private static AiBlendView StateOf(AiAnalysisView a, AiFreshness state, double weight) =>
        new(a.Id, a.Provider, a.CreatedAtUtc, state, weight, AiBlend.EndsAt(a), AiBlend.EndingEvent(a), null);

    /// <param name="quote">Stand des Werts, um den es geht; die anderen seiner Klasse zählen nur in der Bilanz.</param>
    private async Task<(AiAnalysisView Analysis, AiFreshness State, double Weight)?> LatestAsync(AiTarget target, AiQuote quote, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var all = await AnalysesAsync(target.Group, cancellationToken, (target.Id, quote));
        if (all.FirstOrDefault(a => a.Asset == target.Id && a.Report.Ranges is { Count: > 0 } && a.AppRanges.Count > 0) is not { } latest) return null;
        // Ohne Kurs vom Tag der Analyse gilt sie als überholt.
        if (quote.Now(latest.Day) is not { } price) return (latest, AiFreshness.Old, 0);
        var (state, weight) = AiBlend.Judge(latest, Records(all).SingleOrDefault(r => r.Provider == latest.Provider), price, now);
        return (latest, state, weight);
    }

    internal async Task AnalyzeAsync(AiTarget target, AiOrder order, CancellationToken cancellationToken)
    {
        var analyst = Analyst(order.Provider) ?? throw new AiException("Diesen Anbieter kennt die App nicht.");
        var subject = SubjectOf(target.Group);
        // Fällt X aus, geht mit, was gespeichert ist.
        if (order.Posts && subject.TakesPosts) await social.RefreshAsync(cancellationToken);
        var (data, posts) = await CollectAsync(target, order.Provider, order.Posts, cancellationToken);
        if (data is null) throw new AiException(subject.Nothing);
        var reply = await AskAsync(analyst, order.Model, data.Instructions, data.Input, data.Schema, cancellationToken);
        var stored = new Stored(data.Read(reply), data.Base, data.App, analyst.Id, reply.Usage, [.. reply.Sources.Where(s => AiPrompt.IsWeb(s.Url)).Take(20)], reply.Queries, posts);
        await store.AddAsync(new AiAnalysis
        {
            Kind = target.Kind, Asset = target.Id, CreatedAtUtc = clock.GetUtcNow(), Model = reply.Model, Day = data.Day, Price = data.Price, CostUsd = reply.CostUsd, Report = JsonSerializer.Serialize(stored, Json),
        }, cancellationToken);
    }

    private async Task<string> KeyAsync(IAiAnalyst analyst, CancellationToken cancellationToken)
    {
        var encrypted = await keys.EncryptedAsync(analyst.Id, cancellationToken) ?? throw new AiException($"Für {analyst.Name} ist kein Schlüssel hinterlegt.");
        try
        {
            return protector.Unprotect(encrypted);
        }
        catch (System.Security.Cryptography.CryptographicException ex)
        {
            throw new AiException("Der gespeicherte Schlüssel lässt sich nicht mehr entschlüsseln. Bitte trage ihn neu ein.", inner: ex);
        }
    }

    private async Task<(AiCase? Case, int Posts)> CollectAsync(AiTarget target, string provider, bool withPosts, CancellationToken cancellationToken)
    {
        var subject = SubjectOf(target.Group);
        var posts = withPosts && subject.TakesPosts ? await social.ForAiAsync(cancellationToken) : [];
        var record = Records(await AnalysesAsync(target.Group, cancellationToken)).SingleOrDefault(r => r.Provider == provider);
        if (await subject.CollectAsync(target, record, posts, cancellationToken) is not { } data) return (null, posts.Count);
        return (data, posts.Count);
    }

    /// <summary>Alle Analysen einer Klasse, jede am Kurs ihres eigenen Werts gemessen.</summary>
    private async Task<IReadOnlyList<AiAnalysisView>> AnalysesAsync(AiKind kind, CancellationToken cancellationToken, (string Id, AiQuote Quote)? known = null)
    {
        var list = await store.ListAsync(new AiTarget(kind, "", "").Kind, cancellationToken);
        var quotes = new Dictionary<string, AiQuote?>();
        foreach (var id in list.Select(a => a.Asset).Distinct()) quotes[id] = known is { } k && k.Id == id ? k.Quote : await SubjectOf(kind).QuoteAsync(id, cancellationToken);
        return [.. list.Select(a => View(a, quotes[a.Asset]))];
    }

    private static AiAnalysisView View(AiAnalysis a, AiQuote? quote)
    {
        var s = JsonSerializer.Deserialize<Stored>(a.Report, Json)!;
        AiOutcome? outcome = null;
        if (s.Report.Scenarios.Count > 0 && quote?.After(a.Day, AiPrompt.Days) is { } last)
        {
            var change = (last / a.Price - 1) * 100;
            outcome = new(AiPrompt.DirectionOf(change), change);
        }

        var app = s.App ?? [];
        var checks = (s.Report.Ranges ?? []).Select(r => quote?.After(a.Day, r.Days) is { } price && app.SingleOrDefault(x => x.Days == r.Days) is { } b ? new AiCheck(r.Days, price, Inside(r, price), Inside(b, price)) : null).OfType<AiCheck>();
        return new(a.Id, a.Kind, a.Asset, a.CreatedAtUtc, s.Provider ?? Retired, a.Model, a.Day, a.Price, a.CostUsd, s.Usage, s.Report, s.Base, app, [.. checks], outcome, s.Sources ?? [], s.Queries ?? [], s.Posts);

        static bool Inside(AiRange r, double price) => price >= r.Low && price <= r.High;
    }

    /// <summary>Wer lag näher: die KI oder die App?</summary>
    internal static IReadOnlyList<AiRecord> Records(IReadOnlyList<AiAnalysisView> analyses) =>
        [.. analyses.SelectMany(a => a.Checks.Select(c => (a.Provider, Check: c, Ai: Error(a.Report.Ranges!, c), App: Error(a.AppRanges, c)))).GroupBy(x => x.Provider)
            .Select(g => new AiRecord(g.Key, g.Count(), g.Count(x => x.Check.AiInside), g.Count(x => x.Check.AppInside), g.Average(x => x.Ai), g.Average(x => x.App)))];

    private static double Error(IReadOnlyList<AiRange> ranges, AiCheck c) => Math.Abs(ranges.Single(r => r.Days == c.Days).Middle / c.Price - 1);
}
