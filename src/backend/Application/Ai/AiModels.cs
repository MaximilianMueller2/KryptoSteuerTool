using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Application.Ai;

/// <param name="Direction">up (über +10 %), sideways oder down (unter −10 %), jeweils nach 90 Tagen.</param>
public sealed record AiScenario(string Direction, int Probability, string Reason, string Trigger);
/// <param name="Effect">good, neutral oder bad für den Bitcoin-Kurs.</param>
public sealed record AiDriver(string Topic, string Effect, string Text);
public sealed record AiEvent(string When, string What);
/// <param name="Url">Nur Adressen, die in den Suchtreffern der KI oder unter den mitgegebenen Beiträgen vorkamen; sonst <c>null</c>.</param>
public sealed record AiNews(string Text, string? Url);

/// <summary>Kursspanne in USD: zu 80 % zwischen <paramref name="Low"/> und <paramref name="High"/>.</summary>
/// <param name="Reason">Warum die KI von der Rechnung der App abweicht; <c>null</c> bei der App selbst.</param>
public sealed record AiRange(int Days, double Low, double Middle, double High, string? Reason);

/// <summary>Was die KI an der Rechnung der App ändern würde.</summary>
public sealed record AiCorrection(string Topic, string App, string Ai, string Reason);

/// <summary>Urteil der KI über eine Zone oder ein Muster der Chartanalyse.</summary>
/// <param name="Verdict">supports (spricht dafür), open oder doubts (spricht dagegen).</param>
public sealed record AiSignal(string Name, string Timeframe, string Verdict, string Reason);

/// <summary>Kursbereich, in dem nach Ansicht der KI mehrere Stützen zusammenfallen, in USD.</summary>
public sealed record AiZone(double Low, double High, string Reason);

/// <summary>Befund zu einem Thema, das die App nicht messen kann (<see cref="AiPrompt.Topics"/>).</summary>
/// <param name="Effect">good, neutral, bad oder unknown (nichts Belegtes gefunden).</param>
/// <param name="Term">So lange wirkt es: short (Wochen) oder long (Monate).</param>
/// <param name="Url">Nur geprüfte Adressen, siehe <see cref="AiNews"/>.</param>
public sealed record AiFactor(string Topic, string Effect, string Term, string Text, string? Url);

/// <summary>Ereignis, das nur einen der anderen Coins der Prognose betrifft, etwa eine große Freigabe gesperrter Coins.</summary>
public sealed record AiCoinNote(string Symbol, string Effect, string Text, string? Url);

/// <param name="Factors">Befunde zu allem, was die App nicht messen kann; <paramref name="Coins"/> nennt Ereignisse einzelner anderer Coins. Beides fehlt bei Analysen vor dem 27.12.2026.</param>
/// <param name="Zones">Kursbereiche für gestaffelte Käufe; bei älteren Analysen <c>null</c>.</param>
/// <param name="ValidUntil">Tag des nächsten Termins, der die Einschätzung überholt (JJJJ-MM-TT); <paramref name="ValidReason"/> nennt ihn. Fehlt bei älteren Analysen.</param>
/// <param name="Ranges">Von der KI korrigierte Spannen; unplausible fehlen. Bei Analysen vor Dezember 2026 <c>null</c>, ebenso die beiden folgenden.</param>
public sealed record AiReport(
    string Summary, IReadOnlyList<AiScenario> Scenarios, IReadOnlyList<AiDriver> Drivers, string Chart, IReadOnlyList<string> Risks, IReadOnlyList<AiEvent> Events, IReadOnlyList<AiNews> News,
    IReadOnlyList<AiRange>? Ranges = null, IReadOnlyList<AiCorrection>? Corrections = null, IReadOnlyList<AiSignal>? Signals = null, IReadOnlyList<AiZone>? Zones = null, string? ValidUntil = null, string? ValidReason = null,
    IReadOnlyList<AiFactor>? Factors = null, IReadOnlyList<AiCoinNote>? Coins = null);

/// <summary>Verbrauch in Token, samt Zwischenspeicher und Denken, und Zahl der Websuchen.</summary>
public sealed record AiUsage(long Input, long Output, long Searches);

public sealed record AiSource(string Title, string Url);
public sealed record AiModel(string Id, string Name);
public sealed record AiQuestion(string ApiKey, string Model, string Instructions, string Input, string Schema);

/// <param name="CostUsd"><c>null</c>, wenn der Anbieter keine verlässliche Preisliste liefert.</param>
/// <param name="Sources">Treffer der Websuche.</param>
/// <param name="Queries">Suchanfragen, die die KI gestellt hat.</param>
public sealed record AiReply(string Json, string Model, AiUsage Usage, decimal? CostUsd, IReadOnlyList<AiSource> Sources, IReadOnlyList<string> Queries);

/// <summary>Verständliche Meldung für die Oberfläche, nie mit Schlüssel oder Anfrage.</summary>
public sealed class AiException(string message, decimal? costUsd = null, Exception? inner = null) : Exception(message, inner)
{
    public decimal? CostUsd { get; } = costUsd;
}

/// <summary>Port: KI-Dienst. Übergeben werden nur öffentliche Daten.</summary>
public interface IAiAnalyst
{
    /// <summary>Kennung in Adressen und unter der der Schlüssel gespeichert ist.</summary>
    string Id { get; }
    string Name { get; }

    /// <summary>Meldung, wenn die Eingabe offensichtlich kein Schlüssel dieses Dienstes ist; sonst <c>null</c>.</summary>
    string? Reject(string apiKey);

    /// <summary>Auswählbare Modelle, das empfohlene zuerst. Kostenlos, prüft damit auch den Schlüssel.</summary>
    /// <exception cref="AiException">Schlüssel abgelehnt oder Dienst nicht erreichbar.</exception>
    Task<IReadOnlyList<AiModel>> ModelsAsync(string apiKey, CancellationToken cancellationToken);

    /// <exception cref="AiException">Keine verwertbare Antwort.</exception>
    Task<AiReply> AskAsync(AiQuestion question, CancellationToken cancellationToken);
}

public interface IAiStore
{
    /// <summary>Neueste zuerst.</summary>
    Task<IReadOnlyList<AiAnalysis>> ListAsync(CancellationToken cancellationToken);
    Task AddAsync(AiAnalysis analysis, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);
    Task<AiSettings?> SettingsAsync(CancellationToken cancellationToken);
    Task SaveSettingsAsync(AiSettings settings, CancellationToken cancellationToken);
}

/// <param name="Change">Veränderung des Kurses nach 90 Tagen in Prozent.</param>
public sealed record AiOutcome(string Direction, double Change);

/// <summary>Kurs am Ende eines Zeitraums und ob er in der Spanne lag.</summary>
public sealed record AiCheck(int Days, double Price, bool AiInside, bool AppInside);

/// <summary>Bilanz eines Anbieters über alle abgelaufenen Spannen, neben der Rechnung der App für dieselben Tage.</summary>
/// <param name="AiError">Mittlere Abweichung der Mitte vom späteren Kurs, als Anteil.</param>
public sealed record AiRecord(string Provider, int Checks, int AiInside, int AppInside, double AiError, double AppError);

public sealed record AiBase(double Up, double Sideways, double Down);

/// <param name="Base">Wahrscheinlichkeiten allein aus der Rechnung der App, zum Vergleich.</param>
/// <param name="AppRanges">Spannen der App zum Zeitpunkt der Analyse.</param>
/// <param name="Outcome">Was nach 90 Tagen wirklich geschah; <c>null</c>, solange sie nicht vergangen sind.</param>
/// <param name="Posts">So viele Beiträge von X gingen mit.</param>
public sealed record AiAnalysisView(
    Guid Id, DateTimeOffset CreatedAtUtc, string Provider, string Model, DateOnly Day, double Price, decimal? CostUsd, AiUsage? Usage, AiReport Report, AiBase Base, IReadOnlyList<AiRange> AppRanges,
    IReadOnlyList<AiCheck> Checks, AiOutcome? Outcome, IReadOnlyList<AiSource> Sources, IReadOnlyList<string> Queries, int Posts);

public sealed record AiProviderView(string Id, string Name, bool HasKey);
/// <param name="Posts">So viele Beiträge von X könnten gerade mitgehen; <c>null</c>, wenn X nicht verbunden ist.</param>
public sealed record AiView(IReadOnlyList<AiProviderView> Providers, int? Posts, bool Running, string? Error, IReadOnlyList<AiAnalysisView> Analyses, IReadOnlyList<AiRecord> Records, AiRenewal Renewal);
