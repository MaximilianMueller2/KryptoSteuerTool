using System.Security.Cryptography;
using System.Text;

namespace KryptoSteuer.Application.Banking;

/// <summary>
/// Viele Banken erlauben vier Abrufe am Tag, solange niemand am Bildschirm sitzt; wer öfter fragt, kann gesperrt werden. Darum liegen zwischen zwei Abrufen
/// immer acht Stunden, auf jedem Weg, auch nach Fehlversuchen, Neustart, Trennen und Neuverbinden.
/// </summary>
public static class BankFetchLimit
{
    public static readonly TimeSpan Pause = TimeSpan.FromHours(8);

    /// <summary>Zweite Sicherung neben der Pause: Ein Abruf kann doppelt zählen, wenn die Bank einen neuen Versuch verlangt.</summary>
    public const int PerDay = 4;

    /// <summary>Gleitend statt je Kalendertag, weil keine Bank sagt, wann ihr Tag beginnt. 25 Stunden, weil der Tag der Zeitumstellung so lang ist.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromHours(25);

    /// <param name="sameFetch">Neuer Versuch innerhalb eines laufenden Abrufs: Er zählt mit, wartet aber keine Pause ab.</param>
    public static bool Allows(IEnumerable<DateTimeOffset> taken, DateTimeOffset now, bool sameFetch) =>
        sameFetch ? taken.Count(t => t > now - Window) < PerDay : NextAt(taken, now) is null;

    /// <summary>Ab wann der nächste Abruf erlaubt ist; <c>null</c>, wenn das schon jetzt so ist.</summary>
    public static DateTimeOffset? NextAt(IEnumerable<DateTimeOffset> taken, DateTimeOffset now)
    {
        var counting = taken.Where(t => t > now - Window).OrderDescending().ToList();
        if (counting.Count == 0) return null;
        var next = counting[0] + Pause;
        if (counting.Count >= PerDay && counting[PerDay - 1] + Window is var free && free > next) next = free;
        return next > now ? next : null;
    }

    /// <summary>Zählt für ein Konto in der App, ganz gleich, welche Bankkonten die Freigabe enthält.</summary>
    public static string OfConnection(Guid accountId) => $"account:{accountId}";

    /// <summary>Zählt für das echte Bankkonto, auch wenn es zweimal verbunden ist oder neu verbunden wird.</summary>
    /// <param name="identity">Kennung der Bank für das Konto oder seine IBAN.</param>
    public static string OfBankAccount(string identity) => $"bank:{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(identity)))}";
}

public interface IBankFetchStore
{
    /// <summary>
    /// Verbraucht je Schlüssel einen Abruf und hält ihn sofort fest, bevor die Bank gefragt wird. Muss auch nur einer warten, ändert sich nichts und es kommt <c>false</c>.
    /// Gleichzeitige Aufrufe zählen nacheinander.
    /// </summary>
    /// <param name="sameFetch">Neuer Versuch innerhalb eines laufenden Abrufs, siehe <see cref="BankFetchLimit.Allows"/>.</param>
    Task<bool> TryTakeAsync(IReadOnlyCollection<string> keys, DateTimeOffset now, bool sameFetch, CancellationToken cancellationToken);

    /// <summary>Verbraucht alles, was noch frei ist: Die Bank hat selbst gesagt, dass sie heute nicht mehr gefragt werden will.</summary>
    Task ExhaustAsync(IReadOnlyCollection<string> keys, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Verbrauchte Abrufe je Schlüssel, soweit sie noch zählen.</summary>
    Task<IReadOnlyDictionary<string, IReadOnlyList<DateTimeOffset>>> TakenAsync(IReadOnlyCollection<string> keys, DateTimeOffset now, CancellationToken cancellationToken);
}
