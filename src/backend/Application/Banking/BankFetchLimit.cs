using System.Security.Cryptography;
using System.Text;

namespace KryptoSteuer.Application.Banking;

/// <summary>
/// Viele Banken erlauben vier Abrufe am Tag, solange niemand am Bildschirm sitzt; wer öfter fragt, kann gesperrt werden. Diese Grenze gilt für jeden Weg,
/// auf dem ein Abruf entsteht, auch für den Knopf, für Fehlversuche und nach einem Neustart.
/// </summary>
public static class BankFetchLimit
{
    public const int PerDay = 4;

    /// <summary>Gleitend statt je Kalendertag, weil keine Bank sagt, wann ihr Tag beginnt. 25 Stunden, weil der Tag der Zeitumstellung so lang ist.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromHours(25);

    public static int Left(IEnumerable<DateTimeOffset> taken, DateTimeOffset now) => Math.Max(0, PerDay - taken.Count(t => t > now - Window));

    /// <summary>Ab wann wieder ein Abruf frei ist; <c>null</c>, wenn das schon jetzt so ist.</summary>
    public static DateTimeOffset? NextAt(IEnumerable<DateTimeOffset> taken, DateTimeOffset now)
    {
        var counting = taken.Where(t => t > now - Window).OrderDescending().ToList();
        return counting.Count < PerDay ? null : counting[PerDay - 1] + Window;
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
    /// Verbraucht je Schlüssel einen Abruf und hält ihn sofort fest, bevor die Bank gefragt wird. Ist auch nur einer erschöpft, ändert sich nichts und es kommt <c>false</c>.
    /// Gleichzeitige Aufrufe zählen nacheinander.
    /// </summary>
    Task<bool> TryTakeAsync(IReadOnlyCollection<string> keys, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Verbraucht alles, was noch frei ist: Die Bank hat selbst gesagt, dass sie heute nicht mehr gefragt werden will.</summary>
    Task ExhaustAsync(IReadOnlyCollection<string> keys, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Verbrauchte Abrufe je Schlüssel, soweit sie noch zählen.</summary>
    Task<IReadOnlyDictionary<string, IReadOnlyList<DateTimeOffset>>> TakenAsync(IReadOnlyCollection<string> keys, DateTimeOffset now, CancellationToken cancellationToken);
}
