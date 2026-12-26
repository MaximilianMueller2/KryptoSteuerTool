using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Application.Ai;

/// <param name="Direction">up (über +10 %), sideways oder down (unter −10 %), jeweils nach 90 Tagen.</param>
public sealed record AiScenario(string Direction, int Probability, string Reason, string Trigger);
/// <param name="Effect">good, neutral oder bad für den Bitcoin-Kurs.</param>
public sealed record AiDriver(string Topic, string Effect, string Text);
public sealed record AiEvent(string When, string What);
/// <param name="Url">Nur Adressen, die in den Suchtreffern der KI vorkamen; sonst <c>null</c>.</param>
public sealed record AiNews(string Text, string? Url);

public sealed record AiReport(
    string Summary, IReadOnlyList<AiScenario> Scenarios, IReadOnlyList<AiDriver> Drivers, string Chart, IReadOnlyList<string> Risks, IReadOnlyList<AiEvent> Events, IReadOnlyList<AiNews> News);

public sealed record AiUsage(long Input, long Output, long CacheRead, long CacheWrite, long Searches)
{
    public static AiUsage None { get; } = new(0, 0, 0, 0, 0);

    public static AiUsage operator +(AiUsage a, AiUsage b) =>
        new(a.Input + b.Input, a.Output + b.Output, a.CacheRead + b.CacheRead, a.CacheWrite + b.CacheWrite, a.Searches + b.Searches);

    /// <summary>Listenpreise von Claude Opus 5.6 je Million Token und je Websuche, Stand Dezember 2026. Rabatte und ein einspringendes anderes Modell sind nicht berücksichtigt.</summary>
    public decimal CostUsd => (Input * 4m + Output * 20m + CacheRead * 0.2m + CacheWrite * 5m) / 1_000_000m + Searches * 0.01m;
}

/// <param name="Sources">Alle Adressen aus den Suchtreffern.</param>
public sealed record AiReply(string Json, string Model, AiUsage Usage, IReadOnlySet<string> Sources);

/// <summary>Verständliche Meldung für die Oberfläche, nie mit Schlüssel oder Anfrage.</summary>
public sealed class AiException(string message, AiUsage? usage = null, Exception? inner = null) : Exception(message, inner)
{
    public AiUsage Usage { get; } = usage ?? AiUsage.None;
}

/// <summary>Port: KI-Dienst. Übergeben werden nur Marktdaten.</summary>
public interface IAiAnalyst
{
    /// <summary>Prüft den Schlüssel mit einer kostenlosen Abfrage.</summary>
    /// <exception cref="AiException">Schlüssel abgelehnt oder Dienst nicht erreichbar.</exception>
    Task CheckAsync(string apiKey, CancellationToken cancellationToken);

    /// <exception cref="AiException">Keine verwertbare Antwort.</exception>
    Task<AiReply> AskAsync(string apiKey, string instructions, string input, string schema, CancellationToken cancellationToken);
}

public interface IAiStore
{
    Task<string?> EncryptedKeyAsync(CancellationToken cancellationToken);
    /// <param name="encrypted"><c>null</c> löscht den Schlüssel.</param>
    Task SaveKeyAsync(string? encrypted, DateTimeOffset at, CancellationToken cancellationToken);
    /// <summary>Neueste zuerst.</summary>
    Task<IReadOnlyList<AiAnalysis>> ListAsync(CancellationToken cancellationToken);
    Task AddAsync(AiAnalysis analysis, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);
}

/// <param name="Change">Veränderung des Kurses nach 90 Tagen in Prozent.</param>
public sealed record AiOutcome(string Direction, double Change);

/// <param name="Base">Wahrscheinlichkeiten allein aus der Kursschwankung (`PriceOutlook`), zum Vergleich.</param>
/// <param name="Outcome">Was nach 90 Tagen wirklich geschah; <c>null</c>, solange sie nicht vergangen sind.</param>
public sealed record AiAnalysisView(Guid Id, DateTimeOffset CreatedAtUtc, string Model, DateOnly Day, double Price, decimal CostUsd, AiReport Report, AiBase? Base, AiOutcome? Outcome);
public sealed record AiBase(double Up, double Sideways, double Down);

public sealed record AiView(bool HasKey, bool Running, string? Error, IReadOnlyList<AiAnalysisView> Analyses);
