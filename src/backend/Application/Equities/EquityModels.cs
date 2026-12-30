using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Application.Equities;

public interface IEquityStore
{
    Task<(DateTimeOffset AtUtc, string Json)?> LoadAsync(string key, CancellationToken cancellationToken);
    Task SaveAsync(string key, string json, DateTimeOffset atUtc, CancellationToken cancellationToken);
    /// <summary>Hält die Tageskurse eines Fonds fest; daraus wächst eine Kursreihe je Aktie.</summary>
    Task SaveDayAsync(DateOnly day, IReadOnlyDictionary<string, decimal> closes, DateTimeOffset atUtc, CancellationToken cancellationToken);
    /// <returns>Festgehaltene Schlusskurse einer Aktie in US-Dollar, ältester zuerst.</returns>
    Task<IReadOnlyList<SeriesPoint>> ClosesAsync(string id, CancellationToken cancellationToken);
}

/// <param name="HasContact">Eine Kontaktangabe ist hinterlegt; sie selbst wird nie ausgeliefert.</param>
/// <param name="Error">Letzte Störung, für die Oberfläche.</param>
public sealed record SecStatus(bool HasContact, string? Error);

/// <summary>Port: Pflichtmeldungen bei der US-Börsenaufsicht.</summary>
public interface ISecSource
{
    Task<SecStatus> StatusAsync(CancellationToken cancellationToken);
    /// <returns><c>null</c> ohne Kontaktangabe.</returns>
    Task<SecDirectory?> DirectoryAsync(CancellationToken cancellationToken);
    /// <exception cref="HttpRequestException">Nicht erreichbar oder abgelehnt.</exception>
    /// <returns><c>null</c>, wenn das Unternehmen keine auswertbaren Zahlen meldet.</returns>
    Task<CompanyNumbers?> NumbersAsync(int cik, CancellationToken cancellationToken);
    /// <param name="known">Zuletzt Gespeichertes: Schon gelesene Meldungen ändern sich nie und werden nicht noch einmal geholt.</param>
    /// <exception cref="HttpRequestException">Nicht erreichbar oder abgelehnt.</exception>
    /// <returns>Quartalstermine und Geschäfte der Unternehmensführung; <c>null</c>, wenn es keine Meldungen gibt.</returns>
    Task<CompanyEvents?> EventsAsync(int cik, CompanyEvents? known, CancellationToken cancellationToken);
}

/// <summary>Port: Tageskurse von Aktien an einer Börse, die Terminkontrakte darauf anbietet.</summary>
public interface IStockCandles
{
    /// <returns>Schlusskurse in US-Dollar, ältester zuerst; leer, wenn es dort keinen Kontrakt auf diese Aktie gibt.</returns>
    Task<IReadOnlyList<SeriesPoint>> GetAsync(string ticker, CancellationToken cancellationToken);

    /// <summary>Führt die Börse einen Kontrakt auf diese Aktie?</summary>
    Task<bool> IsListedAsync(string ticker, CancellationToken cancellationToken);
}

public sealed record EquityCard(string Id, string Name, string Ticker, string Country, string Sector, double? Weight, decimal? PriceUsd, decimal? PriceEur, DateOnly Day);

/// <param name="Total">Zahl aller Aktien, die sich nachschlagen lassen.</param>
public sealed record EquityList(IReadOnlyList<EquityCard> Items, int Total, SecStatus Sec);

/// <summary>Woran es liegt, wenn die Zahlen des Unternehmens fehlen.</summary>
public enum NumbersState { Ready, Loading, NoContact, NotListed, Unreachable }

/// <param name="Refreshing">Im Hintergrund lädt noch etwas; die Seite fragt gleich noch einmal.</param>
/// <param name="Cik">Nummer bei der US-Börsenaufsicht, für den Verweis auf die Meldungen.</param>
/// <param name="Forecast"><c>null</c>, wenn zu wenige Tageskurse vorliegen.</param>
/// <param name="EventsState">Woran es liegt, wenn Termine und Käufe fehlen.</param>
/// <param name="Results"><c>null</c>, wenn sich in den Meldungen keine Termine erkennen lassen, etwa bei ausländischen Firmen.</param>
/// <param name="Influence">Woher die Bewegungen kamen; nur bei Aktien, die an US-Börsen gehandelt werden, und ab etwa fünf Monaten Kursen.</param>
/// <param name="Ai">Ob eine Analyse der KI noch zählt; <c>null</c> ohne Analyse.</param>
public sealed record EquitySheet(EquityCard Card, NumbersState State, CompanyNumbers? Numbers, CompanyCheck Check, int? Cik, bool Refreshing, SecStatus Sec, StockForecast? Forecast, NumbersState EventsState, ResultDates? Results, InsiderSummary? Insider, StockInfluence? Influence, Ai.AiBlendView? Ai = null);
