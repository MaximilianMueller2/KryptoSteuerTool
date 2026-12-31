using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Model;

namespace KryptoSteuer.Application.Wealth;

/// <summary>Woher die Menge stammt: direkt von der Börse oder dem Broker, aus den importierten Buchungen, von Hand eingetragen, Gewinn und Verlust offener Futures oder ein Sparplan, der seit dem letzten Export gelaufen sein dürfte.</summary>
public enum WealthBasis { Exchange, Bookings, Manual, OpenFutures, Estimated }

/// <summary>Kurs eines Wertpapiers mit dem Tag, für den er gilt.</summary>
/// <param name="AtUtc">Genauer Zeitpunkt, wenn der Kurs aus einem Kauf oder Verkauf stammt.</param>
public sealed record Quote(decimal EurPrice, DateOnly Day, DateTimeOffset? AtUtc = null);

/// <summary>Letzter Kurs eines Produkts, das einen Coin abbildet; gesucht ist der Kurs des Coins zur selben Zeit.</summary>
public sealed record CoinQuote(Guid AssetId, string Coin, DateTimeOffset AtUtc);

/// <param name="ValueEur"><c>null</c>, wenn kein Kurs bekannt ist (nie 0).</param>
/// <param name="ValuedOn">Tag des Werts, wenn er nicht von heute ist.</param>
/// <param name="CostEur">Gezahlter Betrag für genau diese Menge; <c>null</c>, wenn er nicht sicher bekannt ist.</param>
/// <param name="Coin">Coin, dessen aktueller Kurs den Wert bestimmt.</param>
/// <param name="CoinPerUnit">So viele Coins ist eine Einheit wert: 1 bei Coins, geschätzt bei Produkten auf einen Coin.</param>
/// <param name="Uncertain">Es gibt ungeprüfte Buchungen (z. B. Kapitalmaßnahmen), die Menge kann abweichen.</param>
public sealed record WealthPosition(
    WealthClass Class, string Name, string? Symbol, Guid? AccountId, string? Account, decimal? Quantity, decimal? PriceEur, decimal? ValueEur, DateOnly? ValuedOn,
    decimal? CostEur, WealthBasis Basis, bool Uncertain = false, Guid? AssetId = null, Guid? PossessionId = null, string? Coin = null, decimal? CoinPerUnit = null)
{
    /// <summary>Edelmetall nach Gewicht; <see cref="Quantity"/> ist dann das reine Metall in Gramm und <see cref="PriceEur"/> der Kurs je Gramm.</summary>
    public MetalWeight? Metal { get; init; }
    /// <summary>Kredit mit Tilgungsplan; <see cref="ValueEur"/> ist die Restschuld heute.</summary>
    public LoanTerms? Loan { get; init; }
}

/// <summary>Angaben zu einem Edelmetall, so wie eingegeben.</summary>
public sealed record MetalWeight(Metal Kind, decimal Weight, WeightUnit Unit, decimal Fineness);

/// <summary>Angaben zu einem Kredit und was daraus folgt.</summary>
public sealed record LoanTerms(decimal Rate, decimal Payment, DateOnly PaidOffOn, decimal InterestLeft);

/// <summary>Kurs eines Edelmetalls je Gramm.</summary>
/// <param name="Day">Tag, für den er gilt; heute, wenn er laufend ist.</param>
public sealed record MetalPrice(decimal EurPerGram, DateOnly Day);

/// <param name="ValueEur">Summe der Positionen mit bekanntem Wert; bei Schulden negativ.</param>
/// <param name="WithoutValue">Namen der Positionen ohne bekannten Kurs.</param>
public sealed record WealthGroup(WealthClass Class, decimal ValueEur, IReadOnlyList<WealthPosition> Positions, IReadOnlyList<string> WithoutValue);

/// <summary>Verrechnungskonto eines Brokers, dessen Guthaben sich aus den Buchungen nicht ergibt (z. B. wegen Kartenzahlungen).</summary>
public sealed record CashHint(Guid AccountId, string Account);

/// <summary>
/// Woher der Stand eines Kontos kommt: gerade vom Anbieter, dessen letzter bekannter Stand, aus den Buchungen, oder das Geld vom Anbieter und der Rest aus den Buchungen.
/// </summary>
public enum PlaceSource { Live, Stored, Bookings, CashLive }

/// <summary>Wo etwas liegt: ein Konto und wie aktuell sein Stand ist.</summary>
/// <param name="AtUtc">Wann der Anbieter den Stand genannt hat; <c>null</c>, wenn er allein aus Buchungen stammt.</param>
/// <param name="LastBookingUtc">Jüngste Buchung des Kontos.</param>
public sealed record WealthPlace(Guid AccountId, string Account, string Platform, AccountType Type, PlaceSource Source, DateTimeOffset? AtUtc, DateTimeOffset? LastBookingUtc);

/// <param name="Problems">Verständliche Meldungen, wenn eine Börse oder die Kurse nicht erreichbar waren.</param>
public sealed record WealthView(
    DateTimeOffset AtUtc, decimal TotalEur, IReadOnlyList<WealthGroup> Groups, IReadOnlyList<CashHint> CashHints, IReadOnlyList<string> Problems)
{
    /// <summary>Kontostände oder Kurse werden noch geladen; gleich noch einmal fragen.</summary>
    public bool Refreshing { get; init; }

    /// <summary>Alle Konten mit der Herkunft ihres Stands, auch leere.</summary>
    public IReadOnlyList<WealthPlace> Places { get; init; } = [];

    /// <summary>Bewegungen seit dem letzten Export, die noch niemandem zugeordnet sind; waren es Käufe, fehlen sie im Vermögen.</summary>
    public IReadOnlyList<OpenMoves> OpenMoves { get; init; } = [];

    /// <summary>Offene Futures je Konto, auch Konten mit Futures-Handel, bei denen die App keine Positionen kennt.</summary>
    public IReadOnlyList<FuturesAccount> Futures { get; init; } = [];
}

/// <param name="Connected">Die Börse ist verbunden; ohne Verbindung kann die App offene Positionen nicht kennen, weil keine Datei sie nennt.</param>
/// <param name="Positions"><c>null</c>, wenn sie unbekannt sind; das heißt nicht, dass nichts offen ist.</param>
public sealed record FuturesAccount(Guid AccountId, string Account, bool Connected, IReadOnlyList<OpenPosition>? Positions);

/// <summary>Offene Futures-Position mit Werten in Euro, soweit ein Kurs bekannt ist.</summary>
public sealed record OpenPosition(
    string Market, bool Long, string Coin, decimal? Size, decimal? Margin, decimal? MarginEur, decimal? Leverage, decimal? EntryPrice, decimal? MarkPrice, decimal? Result, decimal? ResultEur);

/// <summary>Alles, was der <see cref="WealthBuilder"/> braucht.</summary>
/// <param name="Live">Kontostände der erreichbaren Börsen; sie ersetzen den Bestand laut Buchungen.</param>
/// <param name="LivePrice">Aktueller EUR-Kurs eines Coins oder <c>null</c>.</param>
/// <param name="CoinThen">Kurs des Coins zur Zeit des letzten Kurses, je Wertpapier aus <see cref="WealthBuilder.CoinQuotes"/>.</param>
/// <param name="Quotes">Von Hand eingetragene Kurse von Wertpapieren.</param>
public sealed record WealthInput(
    IReadOnlyList<Account> Accounts, TaxEngineResult Ledger, IReadOnlyList<Transaction> Transactions, IReadOnlyDictionary<Guid, Asset> Assets,
    IReadOnlyDictionary<Guid, IReadOnlyDictionary<string, decimal>> Live, Func<string, decimal?> LivePrice,
    IReadOnlyDictionary<Guid, Quote> Quotes, IReadOnlyList<Possession> Possessions,
    IReadOnlyDictionary<Guid, decimal>? CoinThen = null)
{
    /// <summary>Offene Futures je Konto, soweit die Börse sie nennt; fehlt ein Konto, sind sie unbekannt.</summary>
    public IReadOnlyDictionary<Guid, IReadOnlyList<FuturesPosition>> Positions { get; init; } = new Dictionary<Guid, IReadOnlyList<FuturesPosition>>();

    /// <summary>Letzter bekannter Tageskurs je Coin; er gilt nur, solange kein laufender Kurs da ist.</summary>
    public IReadOnlyDictionary<string, Quote> LastPrices { get; init; } = new Dictionary<string, Quote>();
    /// <summary>Konten, deren Kontostand nur das Geld nennt: Coins und Wertpapiere kommen dort weiter aus den Buchungen.</summary>
    public IReadOnlySet<Guid> CashOnly { get; init; } = new HashSet<Guid>();
    /// <summary>Gewinn oder Verlust offener Futures je Konto und Coin.</summary>
    public IReadOnlyDictionary<Guid, IReadOnlyDictionary<string, decimal>> OpenResults { get; init; } = new Dictionary<Guid, IReadOnlyDictionary<string, decimal>>();
    /// <summary>Depot je Konto, wo der Broker es selbst nennt; es ersetzt die Wertpapiere laut Buchungen, auch wenn es leer ist.</summary>
    public IReadOnlyDictionary<Guid, IReadOnlyList<StandingPaper>> Papers { get; init; } = new Dictionary<Guid, IReadOnlyList<StandingPaper>>();
    /// <summary>Coins je Konto, für die der abgerufene Stand gilt, wo er nicht alle nennt; die übrigen kommen aus den Buchungen.</summary>
    public IReadOnlyDictionary<Guid, IReadOnlySet<string>> Covers { get; init; } = new Dictionary<Guid, IReadOnlySet<string>>();
    /// <summary>Sparpläne, die laut Bank seit dem letzten Export gelaufen sein dürften.</summary>
    public IReadOnlyList<EstimatedBuy> Estimated { get; init; } = [];
    /// <summary>Kurse der eingetragenen Edelmetalle; ohne Kurs bleibt ihr Wert offen.</summary>
    public IReadOnlyDictionary<Metal, MetalPrice> Metals { get; init; } = new Dictionary<Metal, MetalPrice>();
    public DateOnly Today { get; init; }
    public IReadOnlyList<OpeningBalance> Openings { get; init; } = [];
    /// <summary>Abgänge, die laut Nutzer auf ein eigenes Konto gingen: Buchung und Zielkonto.</summary>
    public IReadOnlyDictionary<Guid, Guid>? OwnTransfers { get; init; }
}

public interface IWealthStore
{
    Task<IReadOnlyList<Possession>> ListAsync(CancellationToken cancellationToken);
    Task SaveAsync(Possession possession, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<WealthSnapshot>> SnapshotsAsync(CancellationToken cancellationToken);
    /// <summary>Ersetzt den Stand dieses Tages.</summary>
    Task SaveSnapshotAsync(DateOnly day, IReadOnlyDictionary<WealthClass, decimal> values, CancellationToken cancellationToken);

    /// <summary>Alle von Hand eingetragenen Kurse je Wertpapier, ältester zuerst.</summary>
    Task<IReadOnlyDictionary<Guid, IReadOnlyList<Quote>>> QuotesAsync(CancellationToken cancellationToken);
    Task SaveQuoteAsync(Guid assetId, Quote quote, CancellationToken cancellationToken);
}
