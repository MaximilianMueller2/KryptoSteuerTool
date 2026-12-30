using System.Globalization;
using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Equities;
using KryptoSteuer.Domain.Ledger;
using OutlookHorizon = KryptoSteuer.Application.Assets.OutlookHorizon;

namespace KryptoSteuer.Application.Ai;

/// <summary>Ob die jüngste Analyse noch in die Prognose eingeht, und wenn nicht, warum.</summary>
public enum AiFreshness
{
    Active,
    /// <summary>Älter als <see cref="AiBlend.EndsAfterDays"/> Tage.</summary>
    Old,
    /// <summary>Der Termin, bis zu dem sie galt, ist vorbei, etwa eine Sitzung der US-Notenbank.</summary>
    Event,
    /// <summary>Der Kurs hat die Spanne verlassen, von der sie ausging.</summary>
    Moved,
    /// <summary>Dieser Anbieter lag bisher weiter daneben als die App allein.</summary>
    Worse,
}

/// <param name="Weight">Mit diesem Anteil geht die Korrektur ein, 0 bis <see cref="AiBlend.MaxWeight"/>.</param>
/// <param name="EndsAtUtc">Spätestens dann zählt die Analyse nicht mehr.</param>
/// <param name="Event">Termin, der sie überholt.</param>
/// <param name="Model">Rechnung der App mit eingerechneter Korrektur; <c>null</c>, wenn die Analyse nicht mehr zählt. Nur bei Bitcoin.</param>
/// <param name="Horizons">Dasselbe bei Aktienmärkten und Rohstoffen, nur für Zeiträume, zu denen App und KI eine Spanne nennen; <paramref name="Stock"/> bei einzelnen Aktien.</param>
public sealed record AiBlendView(Guid AnalysisId, string Provider, DateTimeOffset CreatedAtUtc, AiFreshness State, double Weight, DateTimeOffset EndsAtUtc, string? Event, OutlookModel? Model, IReadOnlyList<OutlookHorizon>? Horizons = null, IReadOnlyList<StockRange>? Stock = null);

/// <summary>
/// Rechnet die Korrektur der KI in die Prognose ein. Eine KI kennt aktuelle Ereignisse, ihre Einschätzung veraltet aber schnell. Sie zählt deshalb höchstens zur Hälfte, verliert täglich an Gewicht und fällt nach einer
/// Woche, nach dem nächsten wichtigen Termin oder nach einem großen Kurssprung ganz weg; dann gilt nur die Rechnung der App. Reine Funktionen.
/// </summary>
public static class AiBlend
{
    public const double MaxWeight = 0.5;
    public const int EndsAfterDays = 7;

    /// <summary>So lange zählt eine Analyse mit vollem Gewicht.</summary>
    private const double FullDays = 1;

    /// <summary>Ab so vielen abgelaufenen Spannen entscheidet die Bilanz mit.</summary>
    private const int EnoughChecks = 20;

    /// <summary>So viele Tage nach der längsten Spanne der KI ist ihre Wirkung ausgelaufen.</summary>
    private const int FadeDays = 365;

    /// <summary>Tägliche Erneuerung mit etwas Spielraum, damit sie nicht jeden Tag später liegt. Nach einem Versuch, auch einem gescheiterten, wartet die App.</summary>
    private static readonly TimeSpan Daily = TimeSpan.FromHours(20), Pause = TimeSpan.FromHours(6);

    public static (AiFreshness State, double Weight) Judge(AiAnalysisView analysis, AiRecord? record, double price, DateTimeOffset now)
    {
        if (record is { Checks: >= EnoughChecks } r && r.AiError > r.AppError) return (AiFreshness.Worse, 0);
        var age = (now - analysis.CreatedAtUtc).TotalDays;
        if (age >= EndsAfterDays) return (AiFreshness.Old, 0);
        if (ValidUntil(analysis) is { } until && DateOnly.FromDateTime(now.UtcDateTime) > until) return (AiFreshness.Event, 0);
        // Bei Bitcoin und einzelnen Aktien sind das sieben Tage, bei Aktienmärkten und Rohstoffen ein Monat.
        if (analysis.AppRanges.MinBy(x => x.Days) is { } nearest && (price < nearest.Low || price > nearest.High)) return (AiFreshness.Moved, 0);
        return (AiFreshness.Active, MaxWeight * Math.Min(1, (EndsAfterDays - age) / (EndsAfterDays - FullDays)));
    }

    /// <summary>Termin, der die Analyse überholt; Angaben vor dem Tag der Analyse gelten nicht.</summary>
    public static DateOnly? ValidUntil(AiAnalysisView analysis) => Date(analysis.Report.ValidUntil) is { } day && day >= analysis.Day ? day : null;

    public static DateOnly? Date(string? text) => DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

    public static DateTimeOffset EndsAt(AiAnalysisView analysis)
    {
        var end = analysis.CreatedAtUtc.AddDays(EndsAfterDays);
        return ValidUntil(analysis) is { } until && new DateTimeOffset(until.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) is var day && day < end ? day : end;
    }

    /// <summary>Termin, der die Analyse beendet; <c>null</c>, wenn sie vorher nach einer Woche ausläuft.</summary>
    public static string? EndingEvent(AiAnalysisView analysis) => EndsAt(analysis) < analysis.CreatedAtUtc.AddDays(EndsAfterDays) ? analysis.Report.ValidReason : null;

    /// <summary>Verschiebung der Mitte (logarithmisch) und Faktor der Breite je Tag ab heute. Zwischen den Zeiträumen der KI wird verbunden; eine kurze Spanne verliert ihre Wirkung, je mehr davon schon abgelaufen ist.</summary>
    public static Func<int, (double Shift, double Scale)> Correction(AiAnalysisView analysis, double weight, DateTimeOffset now)
    {
        var age = Math.Max(0, (now - analysis.CreatedAtUtc).TotalDays);
        List<(int Day, double Shift, double Width)> knots = [(0, 0, 0)];
        foreach (var ai in (analysis.Report.Ranges ?? []).OrderBy(r => r.Days))
        {
            if (analysis.AppRanges.FirstOrDefault(r => r.Days == ai.Days) is not { } app) continue;
            var share = weight * Math.Max(0, 1 - age / ai.Days);
            knots.Add((ai.Days, share * Math.Log(ai.Middle / app.Middle), share * (Math.Log(ai.High / ai.Low) / Math.Log(app.High / app.Low) - 1)));
        }

        knots.Add((knots[^1].Day + FadeDays, 0, 0));
        return day =>
        {
            var next = knots.FindIndex(k => k.Day >= day);
            if (next < 0) return (0, 1);
            if (next == 0) return (knots[0].Shift, 1 + knots[0].Width);
            var (a, b) = (knots[next - 1], knots[next]);
            var t = (day - a.Day) / (double)(b.Day - a.Day);
            return (a.Shift + (b.Shift - a.Shift) * t, 1 + a.Width + (b.Width - a.Width) * t);
        };
    }

    /// <summary>Die Rechnung der App mit eingerechneter Korrektur. Zeiträume, die sie selbst nicht zeigt oder zu denen die KI nichts Brauchbares nannte, fehlen.</summary>
    public static IReadOnlyList<OutlookHorizon> Horizons(AssetForecast forecast, AiAnalysisView analysis, double weight, DateTimeOffset now)
    {
        var correction = Correction(analysis, weight, now);
        var known = (analysis.Report.Ranges ?? []).Select(r => r.Days).ToHashSet();
        return [.. forecast.Horizons.Where(h => h.Range is not null && known.Contains(AssetAiPrompt.DaysOf(h.Months)))
            .Select(h => correction(AssetAiPrompt.DaysOf(h.Months)) is var (shift, scale) && forecast.Corrected(h.Months, shift, scale) is { } range ? h with { Range = range } : null).OfType<OutlookHorizon>()];
    }

    /// <summary>Dasselbe für eine einzelne Aktie. Die App selbst kennt dort keine Richtung; verschoben wird nur, was die KI begründet, und höchstens zur Hälfte.</summary>
    public static IReadOnlyList<StockRange> Stock(StockForecast forecast, AiAnalysisView analysis, double weight, DateTimeOffset now)
    {
        var correction = Correction(analysis, weight, now);
        var known = (analysis.Report.Ranges ?? []).Select(r => r.Days).ToHashSet();
        return [.. forecast.Ranges.Where(r => known.Contains(r.Days)).Select(r =>
        {
            var (shift, scale) = correction(r.Days);
            double At(double percent) => (Math.Exp(shift + scale * Math.Log(1 + percent / 100)) - 1) * 100;
            return new StockRange(r.Days, At(r.P10), At(r.P25), At(r.P75), At(r.P90));
        })];
    }

    /// <summary>Ob beim Öffnen der Prognose eine neue Analyse fällig ist. Lag der Anbieter bisher daneben, erneuert die App nicht von selbst.</summary>
    /// <param name="latest">Jüngste Analyse mit Spannen; <c>null</c>, wenn es noch keine gibt.</param>
    public static bool IsDue(AiSettings settings, (AiFreshness State, DateTimeOffset CreatedAtUtc)? latest, DateTimeOffset now) =>
        settings.Renewal != AiRenewal.Off && !(now - settings.TriedAtUtc < Pause)
        && (latest is not { } a || a.State is AiFreshness.Old or AiFreshness.Event or AiFreshness.Moved || (settings.Renewal == AiRenewal.Daily && a.State == AiFreshness.Active && now - a.CreatedAtUtc >= Daily));
}

/// <summary>Zuletzt gerechnete Mischung. Sie ändert sich nur mit dem Kurs, der Analyse und stündlich mit deren Gewicht.</summary>
public sealed class AiBlendCache
{
    private readonly Lock _lock = new();
    private (OutlookResult Outlook, Guid Analysis, long Hour, OutlookModel Model)? _last;

    internal OutlookModel Get(OutlookResult outlook, Guid analysis, DateTimeOffset now, Func<OutlookModel> calculate)
    {
        lock (_lock)
        {
            var hour = now.ToUnixTimeSeconds() / 3600;
            if (_last is not { } l || !ReferenceEquals(l.Outlook, outlook) || l.Analysis != analysis || l.Hour != hour) _last = l = (outlook, analysis, hour, calculate());
            return l.Model;
        }
    }
}
