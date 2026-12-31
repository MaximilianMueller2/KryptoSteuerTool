using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Domain.Ledger;
using AssetClass = KryptoSteuer.Application.Assets.AssetClass;

namespace KryptoSteuer.Application.Ai;

/// <param name="Direction">up (über +10 %), sideways oder down (unter −10 %), jeweils nach 90 Tagen.</param>
public sealed record AiScenario(string Direction, int Probability, string Reason, string Trigger);
/// <param name="Effect">good, neutral oder bad für den Bitcoin-Kurs.</param>
public sealed record AiDriver(string Topic, string Effect, string Text);
public sealed record AiEvent(string When, string What);
/// <param name="Url">Nur Adressen, die in den Suchtreffern der KI oder unter den mitgegebenen Beiträgen vorkamen; sonst <c>null</c>.</param>
public sealed record AiNews(string Text, string? Url);

/// <summary>Kursspanne, bei Bitcoin in USD, sonst gemessen am Kurs bei der Analyse (100): zu 80 % zwischen <paramref name="Low"/> und <paramref name="High"/>.</summary>
/// <param name="Reason">Warum die KI von der Rechnung der App abweicht; <c>null</c> bei der App selbst.</param>
public sealed record AiRange(int Days, double Low, double Middle, double High, string? Reason);

/// <summary>Was die KI an der Rechnung der App ändern würde.</summary>
public sealed record AiCorrection(string Topic, string App, string Ai, string Reason);

/// <summary>Urteil der KI über eine Zone oder ein Muster der Chartanalyse.</summary>
/// <param name="Verdict">supports (spricht dafür), open oder doubts (spricht dagegen).</param>
public sealed record AiSignal(string Name, string Timeframe, string Verdict, string Reason);

/// <summary>Kursbereich, in dem nach Ansicht der KI mehrere Stützen zusammenfallen, in USD.</summary>
public sealed record AiZone(double Low, double High, string Reason);

/// <summary>Befund zu einem Thema, das die App nicht messen kann (<see cref="AiPrompt.Topics"/>, <see cref="AssetAiPrompt.TopicsOf"/>).</summary>
/// <param name="Effect">good, neutral, bad oder unknown (nichts Belegtes gefunden).</param>
/// <param name="Term">So lange wirkt es: short (Wochen) oder long (Monate).</param>
/// <param name="Url">Nur geprüfte Adressen, siehe <see cref="AiNews"/>.</param>
public sealed record AiFactor(string Topic, string Effect, string Term, string Text, string? Url);

/// <summary>Was hinter einem Tag stand, an dem eine Aktie sich anders bewegte als der Markt.</summary>
/// <param name="Url">Nur geprüfte Adressen, siehe <see cref="AiNews"/>.</param>
public sealed record AiMove(DateOnly Day, string Text, string? Url);

/// <summary>Ereignis, das nur einen der anderen Coins der Prognose betrifft, etwa eine große Freigabe gesperrter Coins.</summary>
public sealed record AiCoinNote(string Symbol, string Effect, string Text, string? Url);

/// <param name="Scenarios">Nur bei Bitcoin, ebenso <paramref name="Drivers"/>, <paramref name="Zones"/> und <paramref name="Coins"/>.</param>
/// <param name="Factors">Befunde zu allem, was die App nicht messen kann; <paramref name="Coins"/> nennt Ereignisse einzelner anderer Coins. Beides fehlt bei Analysen vor dem 27.12.2026.</param>
/// <param name="Zones">Kursbereiche für gestaffelte Käufe; bei älteren Analysen <c>null</c>.</param>
/// <param name="ValidUntil">Tag des nächsten Termins, der die Einschätzung überholt (JJJJ-MM-TT); <paramref name="ValidReason"/> nennt ihn. Fehlt bei älteren Analysen.</param>
/// <param name="Moves">Nur bei einzelnen Aktien, ebenso <paramref name="Noise"/>: verbreitete Meldungen, die die KI bewusst nicht zählen ließ.</param>
/// <param name="Ranges">Von der KI korrigierte Spannen; unplausible fehlen. Bei Analysen vor Dezember 2026 <c>null</c>, ebenso die beiden folgenden.</param>
public sealed record AiReport(
    string Summary, IReadOnlyList<AiScenario> Scenarios, IReadOnlyList<AiDriver> Drivers, string Chart, IReadOnlyList<string> Risks, IReadOnlyList<AiEvent> Events, IReadOnlyList<AiNews> News,
    IReadOnlyList<AiRange>? Ranges = null, IReadOnlyList<AiCorrection>? Corrections = null, IReadOnlyList<AiSignal>? Signals = null, IReadOnlyList<AiZone>? Zones = null, string? ValidUntil = null, string? ValidReason = null,
    IReadOnlyList<AiFactor>? Factors = null, IReadOnlyList<AiCoinNote>? Coins = null,
    IReadOnlyList<AiMove>? Moves = null, IReadOnlyList<string>? Noise = null);

/// <summary>Verbrauch in Token, samt Zwischenspeicher und Denken, und Zahl der Websuchen.</summary>
/// <param name="Cached">So viel von <paramref name="Input"/> kam aus dem Zwischenspeicher des Anbieters und kostete nur einen Bruchteil.</param>
public sealed record AiUsage(long Input, long Output, long Searches, long Cached = 0);

public sealed record AiSource(string Title, string Url);
public sealed record AiModel(string Id, string Name);
/// <param name="Search">Im Web suchen lassen. Bei eigenen Finanzdaten nie: Sie könnten sonst in Suchanfragen landen.</param>
public sealed record AiQuestion(string ApiKey, string Model, string Instructions, string Input, string Schema, bool Search = true);

/// <param name="CostUsd"><c>null</c>, wenn der Anbieter keine verlässliche Preisliste liefert.</param>
/// <param name="Sources">Treffer der Websuche.</param>
/// <param name="Queries">Suchanfragen, die die KI gestellt hat.</param>
public sealed record AiReply(string Json, string Model, AiUsage Usage, decimal? CostUsd, IReadOnlyList<AiSource> Sources, IReadOnlyList<string> Queries);

/// <summary>Verständliche Meldung für die Oberfläche, nie mit Schlüssel oder Anfrage.</summary>
public sealed class AiException(string message, decimal? costUsd = null, Exception? inner = null) : Exception(message, inner)
{
    public decimal? CostUsd { get; } = costUsd;
}

/// <summary>Port: KI-Dienst. Übergeben werden nur öffentliche Daten; einzige Ausnahme sind Fragen im Finanzplan nach ausdrücklicher Einwilligung (<see cref="Finance.MoneyAiService"/>).</summary>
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
    /// <summary>Alle Analysen einer Klasse, neueste zuerst.</summary>
    Task<IReadOnlyList<AiAnalysis>> ListAsync(string kind, CancellationToken cancellationToken);
    Task AddAsync(AiAnalysis analysis, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);
    Task<AiSettings?> SettingsAsync(AiTarget target, CancellationToken cancellationToken);
    Task SaveSettingsAsync(AiSettings settings, CancellationToken cancellationToken);
}

/// <param name="Change">Veränderung des Kurses nach 90 Tagen in Prozent.</param>
public sealed record AiOutcome(string Direction, double Change);

/// <summary>Kurs am Ende eines Zeitraums und ob er in der Spanne lag.</summary>
public sealed record AiCheck(int Days, double Price, bool AiInside, bool AppInside);

/// <summary>Bilanz eines Anbieters über alle abgelaufenen Spannen einer Klasse, neben der Rechnung der App für dieselben Tage.</summary>
/// <param name="AiError">Mittlere Abweichung der Mitte vom späteren Kurs, als Anteil.</param>
public sealed record AiRecord(string Provider, int Checks, int AiInside, int AppInside, double AiError, double AppError);

public sealed record AiBase(double Up, double Sideways, double Down);

/// <param name="Base">Wahrscheinlichkeiten allein aus der Rechnung der App, zum Vergleich; nur bei Bitcoin.</param>
/// <param name="AppRanges">Spannen der App zum Zeitpunkt der Analyse.</param>
/// <param name="Outcome">Was nach 90 Tagen wirklich geschah; <c>null</c>, solange sie nicht vergangen sind; nur bei Bitcoin.</param>
/// <param name="Posts">So viele Beiträge von X gingen mit.</param>
public sealed record AiAnalysisView(
    Guid Id, string Kind, string Asset, DateTimeOffset CreatedAtUtc, string Provider, string Model, DateOnly Day, double Price, decimal? CostUsd, AiUsage? Usage, AiReport Report, AiBase? Base, IReadOnlyList<AiRange> AppRanges,
    IReadOnlyList<AiCheck> Checks, AiOutcome? Outcome, IReadOnlyList<AiSource> Sources, IReadOnlyList<string> Queries, int Posts);

/// <param name="Retired">Diesen Anbieter nutzt die App nicht mehr; sein Schlüssel ist noch gespeichert und lässt sich nur noch entfernen.</param>
public sealed record AiProviderView(string Id, string Name, bool HasKey, bool Retired = false);
/// <param name="Posts">So viele Beiträge von X könnten gerade mitgehen; <c>null</c>, wenn X nicht verbunden ist oder für diesen Wert nicht mitgeht.</param>
/// <param name="Busy">Name eines anderen Werts, den die KI gerade prüft; es läuft immer nur eine Prüfung.</param>
/// <param name="Records">Bilanz über alle Werte der Klasse.</param>
public sealed record AiView(IReadOnlyList<AiProviderView> Providers, int? Posts, bool Running, string? Busy, string? Error, IReadOnlyList<AiAnalysisView> Analyses, IReadOnlyList<AiRecord> Records, AiRenewal Renewal);

/// <summary>Was eine KI prüfen kann. Der Name steht klein in Adressen und in der Datenbank.</summary>
public enum AiKind { Crypto, Stocks, Commodities, Equities }

/// <summary>Wert, dessen Prognose die KI prüft.</summary>
public sealed record AiTarget(AiKind Group, string Id, string Name)
{
    public static readonly AiTarget Bitcoin = new(AiKind.Crypto, ForecastService.Coins[0].Symbol, ForecastService.Coins[0].Name);

    /// <summary>Kennung der Klasse in Adressen und in der Datenbank.</summary>
    public string Kind { get; } = Group.ToString().ToLowerInvariant();

    /// <summary>Ohne Angabe Bitcoin; <c>null</c>, wenn die KI diesen Wert nicht prüft. Einzelne Aktien kennt nur <see cref="AiService.FindAsync"/>.</summary>
    public static AiTarget? Of(string? kind, string? id)
    {
        if (kind is null && id is null) return Bitcoin;
        if (kind == Bitcoin.Kind) return Bitcoin.Id.Equals(id, StringComparison.OrdinalIgnoreCase) ? Bitcoin : null;
        return id is not null && AssetCatalog.Find(id.ToLowerInvariant()) is { } asset && new AiTarget(KindOf(asset.Class), asset.Id, asset.Name) is var target && target.Kind == kind ? target : null;
    }

    public static AiKind KindOf(AssetClass kind) => kind switch { AssetClass.Crypto => AiKind.Crypto, AssetClass.Stocks => AiKind.Stocks, _ => AiKind.Commodities };
}

/// <summary>Stand eines Werts, an dem gespeicherte Analysen gemessen werden.</summary>
/// <param name="Now">Heutiger Kurs im Maßstab einer Analyse von diesem Tag; <c>null</c>, wenn der Tag nicht mehr bekannt ist.</param>
/// <param name="After">Kurs so viele Tage nach diesem Tag, im selben Maßstab; <c>null</c>, solange er aussteht.</param>
public sealed record AiQuote(Func<DateOnly, double?> Now, Func<DateOnly, int, double?> After);

/// <summary>Alles für eine Prüfung: was gesendet wird, wovon sie ausgeht und wie die Antwort zu lesen ist.</summary>
/// <param name="App">Spannen der Rechnung der App, ohne Korrektur einer KI.</param>
public sealed record AiCase(string Instructions, string Input, string Schema, DateOnly Day, double Price, IReadOnlyList<AiRange> App, AiBase? Base, Func<AiReply, AiReport> Read);

/// <summary>Was sich je Klasse unterscheidet: Auftrag, Daten, Antwortform und Kursverlauf.</summary>
public interface IAiSubject
{
    bool Covers(AiKind kind);

    /// <summary>Beiträge von X können mitgehen.</summary>
    bool TakesPosts { get; }

    /// <summary>Warum es nichts zu prüfen gibt, wenn <see cref="CollectAsync"/> nichts liefert.</summary>
    string Nothing { get; }

    /// <param name="record">Bisherige Bilanz des Anbieters, der gefragt wird.</param>
    /// <returns><c>null</c> ohne Rechnung der App.</returns>
    Task<AiCase?> CollectAsync(AiTarget target, AiRecord? record, IReadOnlyList<Social.PostView> posts, CancellationToken cancellationToken);

    /// <returns><c>null</c> ohne Kurse.</returns>
    Task<AiQuote?> QuoteAsync(string id, CancellationToken cancellationToken);
}
