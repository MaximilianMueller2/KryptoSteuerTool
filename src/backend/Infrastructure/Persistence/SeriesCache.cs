using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Wealth;

namespace KryptoSteuer.Infrastructure.Persistence;

/// <summary>
/// Hält Marktreihen im Speicher, bis neue Werte gespeichert werden. Viele Rechnungen brauchen dieselben Reihen, und nach dem Start holte sonst jede sie einzeln aus der Datenbank.
/// Alle Reihen zusammen belegen etwa 25 MB. Setzt voraus, dass nur diese App in die Tabelle schreibt; nach einer Wiederherstellung startet sie ohnehin neu.
/// </summary>
public sealed class SeriesCache : RowCache<SeriesPoint>;

/// <summary>Hält die Zusammensetzung der Fonds im Speicher; das Auspacken der langen Listen kostete sonst bei jedem Blick ins Depot Zeit. Eine leere Liste heißt: nicht gespeichert.</summary>
public sealed class FundReportCache : RowCache<FundReport>;

/// <summary>Eigene Kurse je Wertpapier. Sie liegen zwischen über einer Million Marktwerten, und jeder Blick auf das Vermögen braucht sie.</summary>
public sealed class QuoteCache : RowCache<KeyValuePair<Guid, IReadOnlyList<Quote>>>;

/// <summary>Zeilen je Kennung, bis unter ihr etwas Neues gespeichert wird.</summary>
public abstract class RowCache<T>
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, IReadOnlyList<T>> _known = [];
    private readonly Dictionary<string, int> _versions = [];

    /// <summary><c>null</c>, wenn die Kennung noch nicht geladen ist.</summary>
    public IReadOnlyList<T>? Of(string id)
    {
        lock (_lock) return _known.GetValueOrDefault(id);
    }

    public int Version(string id)
    {
        lock (_lock) return _versions.GetValueOrDefault(id);
    }

    /// <summary>Gilt für alle Kennungen noch derselbe Stand?</summary>
    public bool Same(IReadOnlyList<KeyValuePair<string, int>> versions)
    {
        lock (_lock)
        {
            foreach (var (id, version) in versions)
                if (_versions.GetValueOrDefault(id) != version) return false;
            return true;
        }
    }

    /// <param name="version">Stand beim Beginn der Abfrage; wurde währenddessen gespeichert, gilt ihr Ergebnis als überholt.</param>
    public void Keep(string id, IReadOnlyList<T> rows, int version)
    {
        lock (_lock)
            if (_versions.GetValueOrDefault(id) == version) _known[id] = rows;
    }

    public void Drop(string id)
    {
        lock (_lock)
        {
            _known.Remove(id);
            _versions[id] = _versions.GetValueOrDefault(id) + 1;
        }
    }
}
