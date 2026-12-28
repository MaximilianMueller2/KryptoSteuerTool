namespace KryptoSteuer.Application.Risk;

/// <summary>Reihen des Risiko-Barometers. Sie reichen bis in die Fünfzigerjahre zurück und liegen deshalb getrennt von den kürzeren Reihen der Marktlage.</summary>
public static class RiskIds
{
    public const string Prefix = "long-";
    /// <summary>US-Aktien, Monatsdurchschnitt (OECD); Zinsen für zehn Jahre und drei Monate; Baugenehmigungen; Zinsen mittelmäßiger Unternehmen; Verbraucherpreise.</summary>
    public const string Shares = Prefix + "SPASTT01USM661N", Yield10 = Prefix + "GS10", Bill = Prefix + "TB3MS", Permits = Prefix + "PERMIT", Corporate = Prefix + "BAA", Prices = Prefix + "CPIAUCSL";
    /// <summary>Sahm-Regel, Ölpreis, Finanzlage, Kreditvergabe der Banken, Unsicherheit der Wirtschaftspolitik, Marktwert aller US-Aktien und Wirtschaftsleistung.</summary>
    public const string Sahm = Prefix + "SAHMREALTIME", Oil = Prefix + "WTISPLC", Conditions = Prefix + "NFCI", Lending = Prefix + "DRTSCILM", Policy = Prefix + "USEPUINDXD", Equities = Prefix + "NCBEILQ027S", Output = Prefix + "GDP";
    /// <summary>Kriegsdrohungen in den Zeitungen (Geopolitical Risk Index) und Risikoaufschlag auf Unternehmensanleihen (Excess Bond Premium); beide nicht von FRED.</summary>
    public const string Threats = "gpr-threats", BondPremium = "fed-ebp";

    /// <summary>Daraus entsteht die Zahl.</summary>
    public static readonly IReadOnlyList<string> Core = [Shares, Yield10, Bill, Permits, Oil];
    /// <summary>Zur Einordnung.</summary>
    public static readonly IReadOnlyList<string> Context = [Corporate, Prices, Sahm, Conditions, Lending, Policy, Equities, Output];
    public static readonly IReadOnlyList<string> All = [.. Core, .. Context, Threats, BondPremium];
}

/// <summary>Stufe des Tachos, gemessen am Üblichen.</summary>
public enum RiskLevel { Calm, Usual, Raised, High }

/// <summary>Was nach den Monaten geschah, in denen ein Anzeichen anschlug.</summary>
/// <param name="Since">Erstes Jahr mit Daten.</param>
/// <param name="After">Anteil dieser Monate, denen binnen eines Jahres ein Absturz folgte.</param>
/// <param name="Else">Derselbe Anteil in allen übrigen Monaten.</param>
/// <param name="Phases">Getrennte Phasen; nur sie sind voneinander unabhängig.</param>
/// <param name="Steady">Half es in der ersten und in der zweiten Hälfte der Zeit?</param>
public sealed record SignRecord(int Since, int Months, int Phases, double After, double Else, bool Steady);

/// <param name="Area">economy, credit, prices oder politics.</param>
/// <param name="Value">Heutiger Wert in Kurzform.</param>
/// <param name="Limit">Ab wann es anschlägt.</param>
/// <param name="Close">Schlägt nicht an, steht aber kurz davor.</param>
public sealed record RiskSign(string Id, string Area, string Name, string Value, string Limit, bool Active, bool Close, string Reading, string Why, SignRecord? Record);

/// <summary>Was früher geschah, wenn so viele der vier Zeichen anschlugen.</summary>
/// <param name="Share">Anteil der Monate, denen binnen eines Jahres ein Absturz folgte; <c>null</c> ohne Fälle.</param>
/// <param name="Chance">Derselbe Anteil, bei wenigen Fällen zum Üblichen hin gezogen.</param>
public sealed record RiskStep(int Count, int Months, int Phases, double? Share, double Chance);

/// <param name="Depth">Verlust vom Hoch zum Tief, als Anteil (−0,45).</param>
/// <param name="Before">Höchste Zahl der Zeichen in den drei Monaten bis zum Hoch.</param>
/// <param name="Chance">Höchster Stand des Tachos in diesen Monaten, allein aus damals Bekanntem.</param>
/// <param name="Warned">Erster Monat ab drei Monaten vor dem Hoch, in dem mindestens zwei Zeichen anschlugen; <c>null</c>, wenn das bis zum Tief nicht geschah.</param>
/// <param name="Lost">So viel war dann schon verloren.</param>
public sealed record PastCrash(DateOnly Peak, DateOnly Trough, double Depth, int Before, double? Chance, DateOnly? Warned, double? Lost);

/// <summary>Wie gut die Rechnung früher war, immer nur mit damals Bekanntem.</summary>
/// <param name="Skill">Um diesen Anteil war der Fehler (Brier Score) kleiner als beim bloßen Durchschnitt; negativ heißt schlechter.</param>
/// <param name="Alarms">Getrennte Phasen mit mindestens zwei Zeichen.</param>
/// <param name="AlarmsRight">Davon folgte binnen eines Jahres nach einem ihrer Monate ein Absturz.</param>
public sealed record RiskRecord(int Since, int Months, double Skill, int Alarms, int AlarmsRight);

/// <summary>Verlauf des Tachos, wie er damals gestanden hätte; <paramref name="Days"/> sind Tage seit <paramref name="Start"/>.</summary>
public sealed record RiskHistory(DateOnly Start, IReadOnlyList<int> Days, IReadOnlyList<double> Chances);

/// <param name="Day">Monat, bis zu dem gerechnet ist.</param>
/// <param name="Usual">Anteil aller Monate, denen binnen eines Jahres ein Absturz folgte.</param>
/// <param name="Missing">Anzeichen, zu denen gerade Daten fehlen.</param>
public sealed record CrashResult(
    DateOnly Day, double Chance, double Usual, int Active, IReadOnlyList<RiskSign> Signs, IReadOnlyList<RiskSign> Context, IReadOnlyList<RiskStep> Steps, IReadOnlyList<PastCrash> Crashes, RiskRecord Record, RiskHistory History,
    IReadOnlyList<string> Missing);

/// <summary>Ein Ereignis, das Aktien abstürzen lassen könnte, aus Sicht der KI.</summary>
/// <param name="Topic">Kennung aus <see cref="RiskPrompt.Topics"/>.</param>
/// <param name="Probability">Chance in Prozent, dass es in zwölf Monaten eintritt oder sich deutlich verschärft.</param>
/// <param name="Crash">Chance in Prozent, dass Aktien dann mindestens 20 Prozent fallen.</param>
/// <param name="Trend">rising, steady, falling oder unknown.</param>
/// <param name="Threat">Angedrohte oder angekündigte Schritte; leer, wenn nichts belegt ist.</param>
/// <param name="Sign">Woran man früh erkennt, dass es ernst wird.</param>
/// <param name="Url">Nur, wenn die Adresse in den Suchtreffern vorkam.</param>
public sealed record RiskScenario(string Topic, int Probability, int Crash, string Trend, string Text, string Threat, string Sign, string? Url);

public sealed record RiskDate(string When, string What, string? Url);

/// <param name="Probability">Chance eines Absturzes in Prozent.</param>
/// <param name="Reason">Warum sie von der Rechnung der App abweicht oder nicht.</param>
/// <param name="Against">Was gegen einen Absturz spricht.</param>
public sealed record RiskReport(string Summary, int Probability, string Reason, string Against, IReadOnlyList<RiskScenario> Scenarios, IReadOnlyList<RiskDate> Dates);

/// <summary>Ob die jüngste Prüfung noch in den Tacho eingeht, und wenn nicht, warum.</summary>
public enum ReviewState
{
    Active,
    /// <summary>Älter als <see cref="RiskBlend.EndsAfterDays"/> Tage.</summary>
    Old,
    /// <summary>US-Aktien bewegten sich seitdem um mehr als zehn Prozent.</summary>
    Moved,
}

/// <param name="Crashed">Fielen US-Aktien danach um 20 Prozent? <c>null</c>, solange das Jahr läuft und es nicht geschah.</param>
public sealed record RiskReviewView(
    Guid Id, DateTimeOffset CreatedAtUtc, string Provider, string Model, decimal? CostUsd, Ai.AiUsage? Usage, double Chance, double AppChance, RiskReport Report, IReadOnlyList<Ai.AiSource> Sources, IReadOnlyList<string> Queries, bool? Crashed);

/// <param name="State">Stand der jüngsten Prüfung; <c>null</c> ohne eine.</param>
/// <param name="Weight">Mit diesem Anteil geht sie ein.</param>
/// <param name="EndsAtUtc">Spätestens dann zählt sie nicht mehr.</param>
public sealed record RiskAiView(
    IReadOnlyList<Ai.AiProviderView> Providers, bool Running, string? Error, bool Weekly, ReviewState? State, double Weight, DateTimeOffset? EndsAtUtc, IReadOnlyList<RiskReviewView> Reviews);

/// <param name="Chance">Stand des Tachos: die Rechnung der App, bei einer frischen Prüfung zum Teil die der KI; <c>null</c> ohne genügend Daten.</param>
/// <param name="App">Nur die Rechnung der App.</param>
public sealed record RiskView(double? Chance, RiskLevel? Level, CrashResult? App, RiskAiView Ai, bool Refreshing);

/// <param name="Model">Leer: das empfohlene Modell des Anbieters.</param>
public sealed record RiskOrder(string Provider, string? Model);

public interface IRiskStore
{
    /// <summary>Neueste zuerst.</summary>
    Task<IReadOnlyList<Domain.Ledger.RiskReview>> ListAsync(CancellationToken cancellationToken);
    Task AddAsync(Domain.Ledger.RiskReview review, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);
    Task<Domain.Ledger.RiskSettings?> SettingsAsync(CancellationToken cancellationToken);
    Task SaveSettingsAsync(Domain.Ledger.RiskSettings settings, CancellationToken cancellationToken);
}
