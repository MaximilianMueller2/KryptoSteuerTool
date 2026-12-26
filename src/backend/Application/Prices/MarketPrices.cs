namespace KryptoSteuer.Application.Prices;

/// <summary>Marktkurs eines Coins; <paramref name="Precision"/> beschreibt für den Kursnachweis, wie genau der Zeitpunkt getroffen wurde.</summary>
/// <param name="Quote">Währung des Kurses: EUR oder USDT.</param>
/// <param name="Market">Börse und Handelspaar, z. B. „Bitget S/USDT“.</param>
public sealed record MarketPrice(decimal Price, string Quote, DateTimeOffset QuotedAtUtc, string Market, string Precision);

public readonly record struct DailyClose(DateOnly Day, decimal Price);

/// <summary>Port: öffentliche Kurshistorie einer Börse. Übertragen werden nur Coin und Zeitpunkt, keine Angaben des Nutzers.</summary>
public interface IMarketPriceSource
{
    /// <summary>Name der Börse wie in <c>Account.Platform</c>; deren Kurse gelten für eigene Konten zuerst.</summary>
    string Platform { get; }

    /// <summary>
    /// Kurs zum Zeitpunkt, <c>null</c>, wenn der Coin dort (dann) nicht gehandelt wurde. Mit <paramref name="nearest"/> der nächstliegende Kurs
    /// höchstens drei Tage davor oder danach. Nicht erreichbar: <see cref="HttpRequestException"/>.
    /// </summary>
    Task<MarketPrice?> FindAsync(string symbol, DateTimeOffset at, bool nearest, CancellationToken cancellationToken);

    /// <summary>Schlusskurse je Tag (UTC) in <see cref="DailyQuote"/>, für Verläufe; leer, wenn der Coin dort nicht gehandelt wird.</summary>
    Task<IReadOnlyList<DailyClose>> DailyAsync(string symbol, DateOnly from, DateOnly to, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<DailyClose>>([]);

    /// <summary>Währung der Tageskurse: EUR oder USDT.</summary>
    string DailyQuote => "EUR";
}

/// <summary>Port: Datei mit den EZB-Referenzkursen (CSV).</summary>
public interface IEcbRateSource
{
    Task<string> FetchCsvAsync(CancellationToken cancellationToken);
}
