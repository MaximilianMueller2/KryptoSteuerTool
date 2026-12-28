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
}

/// <summary>Port: Tageskurse von Aktien an einer Börse, die Terminkontrakte darauf anbietet.</summary>
public interface IStockCandles
{
    /// <returns>Schlusskurse in US-Dollar, ältester zuerst; leer, wenn es dort keinen Kontrakt auf diese Aktie gibt.</returns>
    Task<IReadOnlyList<SeriesPoint>> GetAsync(string ticker, CancellationToken cancellationToken);
}

public sealed record EquityCard(string Id, string Name, string Ticker, string Country, string Sector, double? Weight, decimal? PriceUsd, decimal? PriceEur, DateOnly Day);

/// <param name="Total">Zahl aller Aktien, die sich nachschlagen lassen.</param>
public sealed record EquityList(IReadOnlyList<EquityCard> Items, int Total, SecStatus Sec);

/// <summary>Woran es liegt, wenn die Zahlen des Unternehmens fehlen.</summary>
public enum NumbersState { Ready, Loading, NoContact, NotListed, Unreachable }

/// <param name="Refreshing">Im Hintergrund lädt noch etwas; die Seite fragt gleich noch einmal.</param>
/// <param name="Cik">Nummer bei der US-Börsenaufsicht, für den Verweis auf die Meldungen.</param>
public sealed record EquitySheet(EquityCard Card, NumbersState State, CompanyNumbers? Numbers, CompanyCheck Check, int? Cik, bool Refreshing, SecStatus Sec);
