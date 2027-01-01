namespace KryptoSteuer.Application.Bitcoin;

/// <summary>Ein Wert je Tag. Ein Werttyp, weil über eine Million davon im Speicher liegen: Als einzelne Objekte belegten sie das Doppelte. „Nicht gefunden“ ist deshalb <c>default</c>, nicht <c>null</c>.</summary>
public readonly record struct SeriesPoint(DateOnly Day, decimal Value);

/// <summary>Namen der gespeicherten Reihen.</summary>
public static class MarketSeries
{
    /// <summary>Lange Kurshistorie in USD, endet meist ein bis zwei Tage vor heute.</summary>
    public const string History = "btc-usd-history";

    /// <summary>Tageskurse der Börse einschließlich des laufenden Tags; ergänzt die Historie am Ende.</summary>
    public const string Recent = "btc-usd-recent";

    public const string FearGreed = "fear-greed";

    /// <summary>Obere Grenze des Zielbands der US-Notenbank in Prozent.</summary>
    public const string FedRate = "fed-rate-upper";

    /// <summary>Bilanzsumme der US-Notenbank in Mio. USD, ein Wert je Woche.</summary>
    public const string FedBalance = "fed-balance";

    /// <summary>Balanced Price und Terminal Price in USD, aus der Blockchain berechnet.</summary>
    public const string Balanced = "btc-balanced-price", Terminal = "btc-terminal-price";
}

/// <summary>Port: öffentliche Quelle einer Tagesreihe. Anfragen enthalten keine Angaben des Nutzers.</summary>
public interface IMarketSeriesSource
{
    string Series { get; }

    /// <summary>Name und Seite des Anbieters, stehen als Quellenangabe am Schaubild.</summary>
    string Provider { get; }
    string Website { get; }

    /// <summary>Frühestens nach dieser Zeit wird erneut gefragt.</summary>
    TimeSpan MaxAge { get; }

    /// <summary>Werte ab dem letzten bekannten Tag (einschließlich), ohne ihn die ganze Reihe.</summary>
    Task<IReadOnlyList<SeriesPoint>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken);
}

/// <summary>Port: aktueller Kurs in USD und EUR.</summary>
public interface IBitcoinTicker
{
    Task<BitcoinPrice> GetAsync(CancellationToken cancellationToken);
}

/// <summary>Port: offenes Interesse am Terminmarkt und Kursspannen der letzten Wochen, je Stunde.</summary>
public interface IOpenInterestSource
{
    Task<IReadOnlyList<OpenInterestHour>> GetAsync(CancellationToken cancellationToken);
}

public interface IMarketSeriesStore
{
    Task<IReadOnlyList<SeriesPoint>> LoadAsync(string series, CancellationToken cancellationToken);
    /// <summary>Holt mehrere Reihen gebündelt, bevor sie einzeln gelesen werden; das spart je Reihe eine Abfrage.</summary>
    Task PreloadAsync(IEnumerable<string> series, CancellationToken cancellationToken) => Task.CompletedTask;
    Task<DateOnly?> LastDayAsync(string series, CancellationToken cancellationToken);

    /// <summary>Letzte Tage vieler Reihen; Reihen ohne Werte fehlen.</summary>
    async Task<IReadOnlyDictionary<string, DateOnly>> LastDaysAsync(IReadOnlyCollection<string> series, CancellationToken cancellationToken)
    {
        var days = new Dictionary<string, DateOnly>();
        foreach (var id in series.Distinct())
            if (await LastDayAsync(id, cancellationToken) is { } day) days[id] = day;
        return days;
    }

    /// <returns><c>false</c>, wenn alles schon genauso gespeichert war.</returns>
    Task<bool> SaveAsync(string series, IReadOnlyList<SeriesPoint> points, CancellationToken cancellationToken);

    /// <summary>
    /// Liefert die Frage „Gilt eine Rechnung mit den hier gelesenen Reihen noch?“. Sie wird erst falsch, wenn sich eine davon wirklich ändert; dass eine Quelle nur geprüft wurde, zählt nicht.
    /// Ohne Gedächtnis des Speichers lautet die Antwort immer nein.
    /// </summary>
    /// <param name="series">Nur diese Reihen beachten; sonst alle, die über diese Instanz gelesen wurden.</param>
    Func<bool> Unchanged(IEnumerable<string>? series = null) => () => false;
}

/// <param name="Change24h">Veränderung in 24 Stunden in Prozent.</param>
public sealed record BitcoinPrice(decimal Usd, decimal? Eur, double? Change24h, DateTimeOffset AtUtc);

/// <param name="Error">Grund des letzten Fehlschlags; <c>null</c>, wenn die Quelle geantwortet hat.</param>
/// <param name="WorkedAtUtc">Letzte brauchbare Antwort.</param>
/// <param name="NextAtUtc">Dann fragt die App von selbst wieder.</param>
/// <param name="Outdated">Die Störung dauert schon so lange, dass Werte fehlen oder spürbar zurückliegen.</param>
/// <param name="Checking">Wird gerade gefragt.</param>
public sealed record SourceStatus(string Id, string Provider, string Website, DateTimeOffset? CheckedAtUtc, string? Error,
    DateTimeOffset? WorkedAtUtc = null, DateTimeOffset? NextAtUtc = null, bool Outdated = false, bool Checking = false);

/// <summary>Tageswerte passend zu <see cref="BitcoinView.Closes"/>; <c>null</c>, solange das Fenster noch nicht gefüllt ist.</summary>
public sealed record BitcoinLines(
    IReadOnlyList<double?> Day50, IReadOnlyList<double?> Day200, IReadOnlyList<double?> Week200, IReadOnlyList<double?> Week20, IReadOnlyList<double?> Week21,
    IReadOnlyList<double?> Year2, IReadOnlyList<double?> Year2x5, IReadOnlyList<double?> Pi111, IReadOnlyList<double?> Pi350x2, IReadOnlyList<double?> Strength,
    IReadOnlyList<double?> Balanced, IReadOnlyList<double?> Terminal);

/// <summary>Lage auf einer Skala von 0 (niedrig, ruhig) bis 100 (überhitzt); Mittel der drei Teile, soweit vorhanden.</summary>
public sealed record CycleGauge(double Value, double? Rainbow, double? TwoYear, double? FearGreed);

/// <param name="Start">Tag des ersten Werts in <paramref name="Closes"/>; danach folgt jeder Kalendertag (UTC).</param>
/// <param name="FilledDays">Tage ohne Kurs in den Quellen, für die der Vortag steht.</param>
public sealed record BitcoinView(
    DateOnly? Start, IReadOnlyList<double> Closes, int FilledDays, BitcoinPrice? Price, BitcoinLines Lines, Rainbow? Rainbow, double? RainbowPosition,
    IReadOnlyList<CycleExtreme> Extremes, IReadOnlyList<DateOnly> Halvings, CycleTheory Theory, IReadOnlyList<DateOnly> PiCrosses,
    IReadOnlyList<SeriesPoint> FearGreed, IReadOnlyList<SeriesPoint> FedRate, IReadOnlyList<SeriesPoint> FedBalance, CycleGauge? Gauge, IReadOnlyList<SourceStatus> Sources)
{
    /// <summary>Im Hintergrund laden noch Quellen; gleich gibt es einen neueren Stand.</summary>
    public bool Refreshing { get; init; }
}
