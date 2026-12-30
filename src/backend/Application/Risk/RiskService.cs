using System.Text.Json;
using KryptoSteuer.Application.Ai;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;
using KryptoSteuer.Domain.Ledger;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace KryptoSteuer.Application.Risk;

/// <summary>Hält die Rechnung, bis neue Werte gespeichert sind oder ein neuer Tag beginnt.</summary>
public sealed class RiskCache
{
    /// <param name="Current">Gelten die Messwerte noch unverändert?</param>
    internal sealed record Entry(Func<bool> Current, DateOnly Day, CrashResult? Result, IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> Series)
    {
        /// <summary>Jüngster Kurs des Fonds auf den S&amp;P 500.</summary>
        public double? Level => Series[MarketIds.LargeCapEtf] is [.., var last] ? (double)last.Value : null;
    }

    internal Entry? Known { get; set; }
}

public sealed class RiskRunner(IServiceScopeFactory scopes, ILogger<RiskRunner> logger) : AiJob(scopes, logger)
{
    /// <returns><c>false</c>, wenn schon eine Prüfung läuft.</returns>
    public bool Start(RiskOrder order) => Start(services => services.GetRequiredService<RiskService>().ReviewAsync(order, CancellationToken.None));
}

/// <summary>Risiko-Barometer der Aktienmärkte: Rechnung aus langen Messreihen, auf Wunsch ergänzt um eine Prüfung der Weltlage durch eine KI. Nur Anzeige, geht nie in die Steuer ein.</summary>
public sealed class RiskService(IRiskStore store, IMarketSeriesStore series, MarketService market, MarketRefresher refresher, AiService ai, AiFindings findings, RiskRunner runner, RiskCache cache, TimeProvider clock)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private const int ShownSources = 30;

    private sealed record Stored(RiskReport Report, AiUsage Usage, IReadOnlyList<AiSource> Sources, IReadOnlyList<string> Queries);

    /// <summary>Stößt fällige Abrufe an und liefert sofort den bisherigen Stand.</summary>
    public async Task<RiskView> GetAsync(CancellationToken cancellationToken)
    {
        market.StartDue();
        var refreshing = refresher.Running;
        // Erst der Zustand, dann die Liste: So fehlt eine gerade fertige Prüfung höchstens in einer Antwort, die noch „läuft“ sagt.
        var (running, error, _) = runner.State;
        var known = await KnownAsync(cancellationToken);
        var (reviews, now) = (await store.ListAsync(cancellationToken), clock.GetUtcNow());
        var latest = reviews.Count == 0 ? null : reviews[0];
        (ReviewState State, double Weight)? judged = latest is null ? null : RiskBlend.Judge(latest.CreatedAtUtc, latest.Level, known.Level, now);
        double? chance = known.Result is not { } app ? null : latest is null ? app.Chance : RiskBlend.Mix(app.Chance, latest.Chance, judged!.Value.Weight);
        return new(
            chance, chance is { } c ? CrashModel.LevelOf(c, known.Result!.Usual) : null, known.Result,
            new(
                await ai.ProvidersAsync(cancellationToken), running, error, (await store.SettingsAsync(cancellationToken))?.Weekly ?? false, judged?.State, judged?.Weight ?? 0, latest?.CreatedAtUtc.AddDays(RiskBlend.EndsAfterDays),
                [.. reviews.Select(r => View(r, known.Series))]),
            refreshing || refresher.Running);
    }

    /// <summary>Text, der an die KI ginge; <c>null</c> ohne genügend Daten.</summary>
    public async Task<string?> InputAsync(string? provider, CancellationToken cancellationToken) => (await CollectAsync(provider, cancellationToken))?.Input;

    private async Task<(string Input, IReadOnlyList<AiFinding> Seen)?> CollectAsync(string? provider, CancellationToken cancellationToken)
    {
        if ((await KnownAsync(cancellationToken)).Result is not { } app) return null;
        var input = RiskPrompt.Input(app, (await market.GetAsync(cancellationToken)).Worlds.FirstOrDefault(w => w.Id == "stocks")?.Signals ?? [], DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime));
        var seen = provider is null ? [] : await findings.ForAsync(provider, AiFindings.Risk, cancellationToken);
        return (AiFindings.Append(input, seen), seen);
    }

    public async Task SaveSettingsAsync(bool weekly, RiskOrder order, CancellationToken cancellationToken) => await store.SaveSettingsAsync(new()
    {
        Weekly = weekly, Provider = order.Provider, Model = string.IsNullOrWhiteSpace(order.Model) ? null : order.Model, TriedAtUtc = (await store.SettingsAsync(cancellationToken))?.TriedAtUtc,
    }, cancellationToken);

    /// <summary>Startet eine Prüfung, wenn die Einstellung es erlaubt und eine fällig ist.</summary>
    public async Task<bool> RenewAsync(CancellationToken cancellationToken)
    {
        if (await store.SettingsAsync(cancellationToken) is not { Weekly: true } settings || ai.Analyst(settings.Provider) is not { } analyst || !await ai.HasKeyAsync(analyst, cancellationToken)) return false;
        var known = await KnownAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var latest = (await store.ListAsync(cancellationToken)).FirstOrDefault();
        if (known.Result is null || !RiskBlend.IsDue(settings, latest is null ? null : (RiskBlend.Judge(latest.CreatedAtUtc, latest.Level, known.Level, now).State, latest.CreatedAtUtc), now)) return false;
        if (!runner.Start(new(settings.Provider, settings.Model))) return false;
        settings.TriedAtUtc = now;
        await store.SaveSettingsAsync(settings, cancellationToken);
        return true;
    }

    internal async Task ReviewAsync(RiskOrder order, CancellationToken cancellationToken)
    {
        var analyst = ai.Analyst(order.Provider) ?? throw new AiException("Diesen Anbieter kennt die App nicht.");
        var asked = await CollectAsync(analyst.Id, cancellationToken);
        var known = await KnownAsync(cancellationToken);
        if (asked is not var (input, seen) || known.Result is not { } app) throw new AiException("Es sind noch nicht genug Daten gespeichert. Versuche es in ein paar Minuten noch einmal.");
        var reply = AiFindings.Resolve(await ai.AskAsync(analyst, order.Model, RiskPrompt.Instructions, input, RiskPrompt.Schema, cancellationToken), seen);
        var report = RiskPrompt.Read(reply);
        await store.AddAsync(new()
        {
            CreatedAtUtc = clock.GetUtcNow(), Provider = analyst.Id, Model = reply.Model, Chance = report.Probability / 100d, AppChance = app.Chance, Level = known.Level, CostUsd = reply.CostUsd,
            Report = JsonSerializer.Serialize(new Stored(report, reply.Usage, [.. reply.Sources.Where(s => AiPrompt.IsWeb(s.Url)).DistinctBy(s => s.Url).Take(ShownSources)], reply.Queries), Json),
        }, cancellationToken);
    }

    private async Task<RiskCache.Entry> KnownAsync(CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        if (cache.Known is { } known && known.Day == today && known.Current()) return known;
        string[] ids = [.. RiskIds.All, MarketIds.LargeCapEtf];
        var data = new Dictionary<string, IReadOnlyList<SeriesPoint>>();
        await series.PreloadAsync(ids, cancellationToken);
        foreach (var id in ids) data[id] = await series.LoadAsync(id, cancellationToken);
        return cache.Known = new(series.Unchanged(ids), today, CrashModel.Calculate(data, today), data);
    }

    private RiskReviewView View(RiskReview r, IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> data)
    {
        var s = JsonSerializer.Deserialize<Stored>(r.Report, Json)!;
        return new(
            r.Id, r.CreatedAtUtc, r.Provider, r.Model, r.CostUsd, s.Usage, r.Chance, r.AppChance, s.Report, s.Sources, s.Queries,
            CrashModel.Crashed(data, DateOnly.FromDateTime(r.CreatedAtUtc.UtcDateTime), DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime)));
    }
}
