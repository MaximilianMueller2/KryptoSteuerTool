using System.Globalization;

namespace KryptoSteuer.Application.Ledger;

/// <summary>
/// Zeitraum, den eine Quelle abdeckt. API-Abrufe liefern alle Buchungen ihres Zeitfensters (<see cref="FromApi"/>);
/// eine hochgeladene Datei gilt von ihrer ersten bis zu ihrer letzten Buchung als vollständig (das Exportdatum steht nicht in der Datei).
/// </summary>
public sealed record CoverageInterval(DateTimeOffset FromUtc, DateTimeOffset ToUtc, bool FromApi);

/// <summary>Zeitraum, in dem möglicherweise Buchungen fehlen.</summary>
public sealed record LedgerGap(DateTimeOffset FromUtc, DateTimeOffset ToUtc);

public enum LedgerState { Empty, Complete, Warning, Gap }

/// <summary>Worauf „lückenlos bis“ beruht: Stand des letzten API-Abrufs oder letzte Buchung der hochgeladenen Dateien.</summary>
public enum CoverageBasis { Api, File }

public sealed record LedgerCoverageResult(
    LedgerState State,
    DateTimeOffset? CompleteUntilUtc,
    CoverageBasis? Basis,
    IReadOnlyList<LedgerGap> Gaps,
    DateTimeOffset? NextSyncDeadlineUtc,
    IReadOnlyList<string> Hints);

/// <summary>
/// Berechnet, bis wann der Datenbestand eines Kontos lückenlos ist. Eine Lücke entsteht, wenn ein API-Abruf erst nach dem Ende
/// der bisherigen Daten beginnt (die API reicht nur begrenzt zurück, z. B. 90 Tage bei Bitget). Zwischen zwei Dateien wird keine
/// Lücke gemeldet: ohne Buchungen in der Zwischenzeit ist dort nichts erkennbar.
/// </summary>
public static class LedgerCoverage
{
    /// <summary>Kleine Abweichungen (Sekunden, Zeitzonen-Rundung) gelten nicht als Lücke.</summary>
    private static readonly TimeSpan Tolerance = TimeSpan.FromMinutes(1);

    /// <summary>So viele Tage vor Ablauf der API-Grenze wird an den nächsten Abruf erinnert.</summary>
    public const int ReminderDays = 30;

    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    public static LedgerCoverageResult Compute(
        IReadOnlyList<CoverageInterval> intervals, int? apiHistoryDays, DateTimeOffset now)
    {
        if (intervals.Count == 0)
            return new LedgerCoverageResult(LedgerState.Empty, null, null, [], null, []);

        var ordered = intervals.OrderBy(i => i.FromUtc).ThenBy(i => i.FromApi).ToList();
        var gaps = new List<LedgerGap>();
        var end = ordered[0].ToUtc;
        foreach (var next in ordered.Skip(1))
        {
            if (next.FromApi && next.FromUtc > end + Tolerance)
                gaps.Add(new LedgerGap(end, next.FromUtc));
            if (next.ToUtc > end) end = next.ToUtc;
        }

        var latest = ordered.MaxBy(i => (i.ToUtc, i.FromApi))!;
        var hints = new List<string>();

        foreach (var gap in gaps)
            hints.Add($"Vom {Day(gap.FromUtc)} bis {Day(gap.ToUtc)} fehlen möglicherweise Transaktionen: Die API liefert nur die letzten " +
                      $"{apiHistoryDays ?? 90} Tage. Falls du in dieser Zeit gehandelt hast, lade einen CSV-Export hoch, der diesen Zeitraum enthält; " +
                      "doppelte Buchungen werden automatisch übersprungen.");

        // Beginnt der Bestand mit einem API-Abruf, fehlt die Historie davor (Dateien liefern immer ein eigenes Intervall);
        // außer die API reicht unbegrenzt zurück oder der Abruf deckt laut Quelle mehr ab als ihre Grenze (z. B. weil es die Börse davor nicht gab).
        if (ordered[0].FromApi && apiHistoryDays is { } limit && ordered[0].ToUtc - ordered[0].FromUtc <= TimeSpan.FromDays(limit + 1))
            hints.Add($"Ältere Transaktionen vor dem {Day(ordered[0].FromUtc)} liefert die API nicht. Lade dafür einmal den vollständigen " +
                      "CSV-Export hoch; danach genügt „Jetzt synchronisieren“, neue Buchungen werden angehängt.");

        DateTimeOffset? deadline = null;
        var lastApi = ordered.Where(i => i.FromApi).Select(i => (DateTimeOffset?)i.ToUtc).Max();
        if (lastApi is { } apiEnd && apiHistoryDays is { } days)
        {
            deadline = apiEnd.AddDays(days);
            if (now > deadline)
                hints.Add($"Der letzte Abruf ist vom {Day(apiEnd)} und damit länger als {days} Tage her. Transaktionen vom {Day(apiEnd)} " +
                          $"bis {Day(now.AddDays(-days))} kann die API nicht mehr liefern; dafür brauchst du einen CSV-Export.");
            else if (now > deadline.Value.AddDays(-ReminderDays))
                hints.Add($"Bitte spätestens am {Day(deadline.Value)} erneut synchronisieren. Die API reicht nur {days} Tage zurück, " +
                          "danach entstünde eine Lücke.");
        }

        var state = gaps.Count > 0 ? LedgerState.Gap : hints.Count > 0 ? LedgerState.Warning : LedgerState.Complete;
        var completeUntil = gaps.Count > 0 ? gaps[0].FromUtc : latest.ToUtc;
        var basis = gaps.Count > 0
            ? ordered.Where(i => i.ToUtc <= gaps[0].FromUtc).MaxBy(i => i.ToUtc)!.FromApi ? CoverageBasis.Api : CoverageBasis.File
            : latest.FromApi ? CoverageBasis.Api : CoverageBasis.File;

        return new LedgerCoverageResult(state, completeUntil, basis, gaps, deadline, hints);
    }

    internal static string Day(DateTimeOffset utc) =>
        TaxEngine.Time.BerlinTime.DateOf(utc).ToString("dd.MM.yyyy", German);
}
