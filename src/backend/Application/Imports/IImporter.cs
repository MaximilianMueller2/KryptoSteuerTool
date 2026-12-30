using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Application.Imports;

/// <summary>Eingabe eines Imports: Datei bzw. gespeicherte API-Antwort, roh.</summary>
/// <param name="Options">Optionale Importoptionen, z. B. <c>timeZone</c> ("+02:00", "UTC+2", "UTC").</param>
public sealed record ImportInput(string FileName, byte[] Content, IReadOnlyDictionary<string, string>? Options = null);

/// <summary>
/// Eine Importquelle (Bitget, Trade Republic, ...). Ablauf: <see cref="Parse"/> liest Rohdaten,
/// <see cref="Normalize"/> macht daraus Buchungen. Unbekannte Typen werden nie verworfen,
/// sondern als <see cref="TransactionType.Unknown"/> mit Status NeedsReview geliefert.
/// </summary>
public interface IImporter
{
    /// <summary>Eindeutiger Quellname, z. B. "bitget-csv". Wird in RawRecord und Transaction gespeichert.</summary>
    string Source { get; }

    bool CanHandle(ImportInput input);

    /// <summary>Liest die Rohzeilen. Zeilen, die sich nicht lesen lassen, werden über <see cref="ImportContext.AddError"/> gemeldet.</summary>
    IEnumerable<RawRecord> Parse(ImportInput input, ImportContext context);

    /// <summary>Wirft <see cref="ImportRowException"/>, wenn die Zeile nicht normalisierbar ist.</summary>
    IReadOnlyList<Transaction> Normalize(RawRecord record, ImportContext context);

    /// <summary>
    /// Zeitfenster, für das die Quelle alle Buchungen liefert (vollständiger API-Abruf); <c>null</c> bei Dateien
    /// und bei Abrufen, in denen ein Endpunkt ausgefallen ist.
    /// </summary>
    ImportPeriod? DeclaredPeriod(ImportInput input) => null;

    /// <summary>Wie viele Tage die API der Quelle zurückreicht (z. B. 90 bei Bitget); <c>null</c> bei Dateien und APIs mit voller Historie.</summary>
    int? HistoryLimitDays => null;

    /// <summary>Ob die Quelle Abrufe einer API verarbeitet (sonst: hochgeladene Dateien).</summary>
    bool IsApi => HistoryLimitDays is not null;

    /// <summary>
    /// Unter welchen Nummern dieselbe Buchung bei anderen Quellen derselben Börse steht (z. B. Bitget-CSV <c>futures:1</c> und Bitget-API
    /// <c>futures-bills:1</c>). Liegt sie dort schon vor, gilt sie als Duplikat, auch wenn die Mengen anders gerundet sind.
    /// </summary>
    IReadOnlyList<SourceId> TwinsOf(string externalId) => [];

    /// <summary>
    /// Datei und Schnittstelle dieser Börse stellen Gebühren verschieden dar. Dann gilt eine Buchung schon als dieselbe, wenn zum selben Zeitpunkt dieselbe Menge
    /// desselben Coins in dieselbe Richtung ging.
    /// </summary>
    bool MatchesByCoin => false;

    /// <summary>
    /// Konto, zu dem Dateien dieser Quelle gehören (Plattform, Vorgaben fürs Anlegen); <c>null</c> bei Quellen ohne feste Plattform
    /// wie dem allgemeinen CSV. Damit ordnet der Sammel-Upload Dateien ohne Rückfrage zu.
    /// </summary>
    AccountPreset? Preset => null;

    /// <summary>
    /// Erklärt eine Datei dieser Plattform, die <see cref="CanHandle"/> nicht importiert (Übersicht ohne eigene Buchungen oder noch nicht
    /// unterstützt); <c>null</c>, wenn die Datei unbekannt ist.
    /// </summary>
    ImportFileNote? Describe(ImportInput input) => null;

    /// <summary>
    /// Teilbereich des Kontos, den eine Datei abdeckt, wenn die Quelle mehrere getrennt exportiert (Bitget: Spot, Futures); sonst <c>null</c>.
    /// Fehlende Historie wird je Bereich beurteilt.
    /// </summary>
    string? SectionOf(ImportInput input) => null;
}

/// <summary>Nummer einer Buchung bei einer bestimmten Quelle.</summary>
public sealed record SourceId(string Source, string ExternalId);

/// <summary>Warum eine bekannte Datei nicht importiert wird.</summary>
/// <param name="IsProblem"><c>true</c>, wenn dadurch Buchungen fehlen.</param>
/// <param name="CoveredBy">Erkennt die Datei, in der dieselben Buchungen stehen; fehlt sie im Upload, gilt <paramref name="MissingReason"/>.</param>
public sealed record ImportFileNote(string Reason, bool IsProblem, Func<ImportInput, bool>? CoveredBy = null, string? MissingReason = null);

/// <summary>Plattform einer Quelle und Vorgaben, falls das Konto noch angelegt werden muss.</summary>
public sealed record AccountPreset(string Name, string Platform, AccountType Type, string? Country);

/// <summary>Zeitraum [From, To] in UTC.</summary>
public sealed record ImportPeriod(DateTimeOffset FromUtc, DateTimeOffset ToUtc);

/// <summary>Eine Zeile ist fehlerhaft; Grund wird mit Zeilennummer im Importbericht gemeldet.</summary>
public sealed class ImportRowException(string reason) : Exception(reason);
