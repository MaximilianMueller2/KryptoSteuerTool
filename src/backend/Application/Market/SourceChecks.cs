using System.Security.Cryptography;
using System.Text;

namespace KryptoSteuer.Application.Market;

/// <param name="AtUtc">Letzte Frage an die Quelle.</param>
/// <param name="WorkedAtUtc">Letzte brauchbare Antwort; <c>null</c>, wenn es noch keine gab.</param>
/// <param name="Failures">Fehlversuche hintereinander.</param>
public sealed record SourceCheck(DateTimeOffset AtUtc, DateTimeOffset? WorkedAtUtc, string? Error, int Failures)
{
    /// <summary>Wartezeit nach Fehlversuchen. Sie wächst, damit eine länger gestörte Quelle nicht bei jedem Besuch der Seite neu gefragt wird.</summary>
    private static readonly TimeSpan[] Pauses = [TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15), TimeSpan.FromHours(1), TimeSpan.FromHours(6)];

    public DateTimeOffset NextAt(TimeSpan maxAge) => AtUtc + (Error is null ? maxAge : Pauses[Math.Clamp(Failures, 1, Pauses.Length) - 1]);

    /// <summary>Eine kurze Störung fällt niemandem auf; erst wenn die Werte spürbar zurückliegen, ist sie einen Hinweis wert.</summary>
    public bool IsOutdated(DateTimeOffset now, TimeSpan maxAge) => Error is not null && (WorkedAtUtc is not { } worked || now - worked > maxAge + TimeSpan.FromDays(1));
}

/// <summary>Port: merkt sich je Quelle den letzten Abruf über Neustarts hinweg.</summary>
public interface ISourceCheckStore
{
    /// <param name="series">Je Quelle die Kennung ihrer heutigen Reihen; passt sie nicht mehr, fehlt die Quelle in der Antwort.</param>
    Task<IReadOnlyDictionary<string, SourceCheck>> LoadAsync(IReadOnlyDictionary<string, string> series, CancellationToken cancellationToken);

    Task SaveAsync(string source, string series, SourceCheck check, CancellationToken cancellationToken);
}

public static class SourceErrors
{
    /// <summary>Kurzer Grund für die Oberfläche.</summary>
    public static string Of(Exception ex) => ex switch
    {
        Licensing.LicenceException => "Darf hier nicht öffentlich gezeigt werden",
        HttpRequestException { StatusCode: { } code } => $"Nicht erreichbar (Fehler {(int)code})",
        HttpRequestException => "Nicht erreichbar",
        TaskCanceledException => "Antwortet zu langsam",
        _ => "Antwort nicht lesbar",
    };

    /// <summary>Kennung einer Liste von Reihen, unabhängig von der Länge.</summary>
    public static string KeyOf(IEnumerable<string> series) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('|', series))))[..16];
}
