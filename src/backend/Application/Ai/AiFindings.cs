using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Risk;

namespace KryptoSteuer.Application.Ai;

/// <summary>Belegter Befund einer früheren Analyse.</summary>
/// <param name="Kind">Klasse des Werts, für den gesucht wurde; <see cref="AiFindings.Risk"/> beim Black-Swan-Barometer.</param>
/// <param name="About">Name dieses Werts.</param>
public sealed record AiFinding(string Kind, string About, string Topic, string Text, string? Url, DateTimeOffset AtUtc);

/// <summary>
/// Zinsen, Konjunktur, Zölle und Weltlage betreffen viele Werte. Was die KI dazu gerade erst belegt gefunden hat, bekommt sie beim nächsten Wert mit und sucht nur noch, was fehlt oder neu ist.
/// Weitergegeben wird nur die Tatsache mit ihrer Quelle, nie ihre frühere Wirkung: Die beurteilt die KI je Wert neu.
/// </summary>
public sealed partial class AiFindings(IAiStore store, IRiskStore risks, TimeProvider clock)
{
    public const string Risk = "risk";

    /// <summary>Nur bei Claude. Google untersagt, Antworten mit Google-Suche für andere Zwecke weiterzuverwenden (docs/13-ki-analyse.md).</summary>
    private const string Allowed = "claude";

    /// <summary>Danach gilt ein Befund als zu alt, um eine Suche zu ersetzen.</summary>
    private static readonly TimeSpan Fresh = TimeSpan.FromDays(2);

    private const int PerTopic = 2;

    /// <summary>Themen, die in mehreren Aufträgen dasselbe fragen, unter ihren dortigen Kennungen.</summary>
    private static readonly IReadOnlyList<(string Kind, string Topic)[]> Shared =
    [
        [("crypto", "policy"), ("crypto", "liquidity"), ("stocks", "policy"), ("commodities", "dollar"), (Risk, "rates")],
        [("crypto", "data"), ("stocks", "data")],
        [("crypto", "geopolitics"), ("stocks", "trade"), ("commodities", "shipping"), (Risk, "trade")],
        [("crypto", "geopolitics"), ("stocks", "geopolitics"), ("commodities", "shipping"), (Risk, "war"), (Risk, "energy")],
        [("crypto", "budget"), ("stocks", "politics"), (Risk, "debt"), (Risk, "politics")],
    ];

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private sealed record Kept(KeptReport? Report, string? Provider);
    private sealed record KeptReport(IReadOnlyList<AiFactor>? Factors);
    private sealed record KeptRisk(KeptScenarios? Report);
    private sealed record KeptScenarios(IReadOnlyList<RiskScenario>? Scenarios);

    /// <param name="kind">Klasse des Werts, der jetzt geprüft wird.</param>
    public async Task<IReadOnlyList<AiFinding>> ForAsync(string provider, string kind, CancellationToken cancellationToken)
    {
        if (provider != Allowed || !Shared.Any(group => group.Any(t => t.Kind == kind))) return [];
        var now = clock.GetUtcNow();
        var found = new List<AiFinding>();
        foreach (var of in Shared.SelectMany(group => group).Select(t => t.Kind).Where(k => k != Risk).Distinct())
        {
            foreach (var a in (await store.ListAsync(of, cancellationToken)).TakeWhile(a => now - a.CreatedAtUtc <= Fresh))
            {
                if (JsonSerializer.Deserialize<Kept>(a.Report, Json) is not { Report.Factors: { } factors } kept || (kept.Provider ?? Allowed) != provider) continue;
                var name = of == AiTarget.Bitcoin.Kind ? AiTarget.Bitcoin.Name : AssetCatalog.Find(a.Asset)?.Name ?? a.Asset;
                found.AddRange(factors.Select(f => new AiFinding(of, name, f.Topic, f.Text, f.Url, a.CreatedAtUtc)));
            }
        }

        foreach (var r in (await risks.ListAsync(cancellationToken)).TakeWhile(r => now - r.CreatedAtUtc <= Fresh).Where(r => r.Provider == provider))
            found.AddRange((JsonSerializer.Deserialize<KeptRisk>(r.Report, Json)?.Report?.Scenarios ?? []).Select(s => new AiFinding(Risk, "Weltlage", s.Topic, s.Text, s.Url, r.CreatedAtUtc)));
        return Pick(found, kind, now);
    }

    /// <summary>Zu jedem Thema, das auch der jetzige Auftrag stellt, die neuesten Befunde mit Quelle.</summary>
    public static IReadOnlyList<AiFinding> Pick(IReadOnlyList<AiFinding> all, string kind, DateTimeOffset now)
    {
        var usable = all.Where(f => now - f.AtUtc <= Fresh && !string.IsNullOrWhiteSpace(f.Text) && f.Url is { } url && AiPrompt.IsWeb(url) && !IsPost(url)).OrderByDescending(f => f.AtUtc).ToList();
        var picked = new List<AiFinding>();
        foreach (var group in Shared.Where(g => g.Any(t => t.Kind == kind)))
            picked.AddRange(usable.Where(f => group.Contains((f.Kind, f.Topic)) && picked.All(p => p.Url != f.Url)).DistinctBy(f => f.Url).Take(PerTopic).ToList());
        return picked;
    }

    public static string Append(string input, IReadOnlyList<AiFinding> findings)
    {
        if (findings.Count == 0) return input;
        var b = new StringBuilder(input).Append("\n## Schon nachgesehen\n")
            .Append("Das hast du in den letzten zwei Tagen für andere Werte mit Quelle gefunden (Zeiten in UTC). Suche es nicht noch einmal, sondern nur, was für diesen Wert fehlt oder seitdem neu ist. ")
            .Append("Beurteile die Wirkung auf diesen Wert neu. Stützt du dich darauf, genügt als url die Kennung, etwa B1.\n");
        foreach (var (f, i) in findings.Select((f, i) => (f, i))) b.Append(CultureInfo.InvariantCulture, $"- B{i + 1} {f.About}, {f.AtUtc.UtcDateTime:dd.MM. HH:mm}: {f.Text}\n");
        return b.ToString();
    }

    /// <summary>Setzt für jede Kennung wieder die Adresse ein und zählt sie als Quelle.</summary>
    public static AiReply Resolve(AiReply reply, IReadOnlyList<AiFinding> findings)
    {
        if (findings.Count == 0) return reply;
        var used = new List<AiSource>();
        var json = Mark().Replace(reply.Json, m =>
        {
            if (!int.TryParse(m.Groups["n"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n < 1 || n > findings.Count) return m.Value;
            var f = findings[n - 1];
            used.Add(new(f.About, f.Url!));
            return m.Groups["key"].Value + JsonSerializer.Serialize(f.Url, Json);
        });
        return reply with { Json = json, Sources = [.. reply.Sources, .. used.DistinctBy(s => s.Url).Where(s => reply.Sources.All(r => r.Url != s.Url))] };
    }

    private static bool IsPost(string url) => new Uri(url).Host is var host && (host is "x.com" or "twitter.com" || host.EndsWith(".x.com", StringComparison.Ordinal) || host.EndsWith(".twitter.com", StringComparison.Ordinal));

    [GeneratedRegex(@"(?<key>""url""\s*:\s*)""B(?<n>\d{1,2})""")]
    private static partial Regex Mark();
}
