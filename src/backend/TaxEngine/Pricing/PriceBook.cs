namespace KryptoSteuer.TaxEngine.Pricing;

/// <summary>Ein EUR-Kurs je Einheit mit Quelle (jede Bewertung nennt ihre Quelle).</summary>
/// <param name="QuotedAtUtc">Zeitpunkt des verwendeten Kurses (für den Kursnachweis), falls bekannt.</param>
public sealed record PriceLookup(decimal EurPrice, string Source, DateTimeOffset? QuotedAtUtc = null);

/// <summary>Kursauskunft für die Engine. Fehlt ein Kurs, liefert sie <c>null</c>; die Engine nimmt dann nie 0 EUR an.</summary>
public interface IPriceBook
{
    PriceLookup? Find(Guid assetId, DateTimeOffset at);
}

/// <summary>
/// Kurse im Speicher. <see cref="Find"/> liefert den letzten Kurs zum Zeitpunkt oder davor, höchstens <see cref="MaxAge"/> alt
/// (Standard 5 Tage, damit Wochenenden und Feiertage bei EZB-Tageskursen überbrückt werden; je Kurs kürzer einstellbar; mit 0 gilt er nur für genau seinen Zeitpunkt). Bei gleichem Zeitpunkt gilt der zuletzt hinzugefügte.
/// Sortiert wird erst bei der ersten Abfrage; danach darf aus mehreren Threads gelesen werden.
/// </summary>
public sealed class InMemoryPriceBook(TimeSpan? maxAge = null) : IPriceBook
{
    private readonly record struct Quote(long Ticks, DateTimeOffset At, decimal Price, string Source, long MaxAge);

    private readonly Dictionary<Guid, List<Quote>> _added = [];
    private volatile Dictionary<Guid, Quote[]>? _sorted;

    public TimeSpan MaxAge { get; } = maxAge ?? TimeSpan.FromDays(5);

    public InMemoryPriceBook Add(Guid assetId, DateTimeOffset at, decimal eurPrice, string source, TimeSpan? maxAge = null)
    {
        if (!_added.TryGetValue(assetId, out var list)) _added[assetId] = list = [];
        var utc = at.ToUniversalTime();
        list.Add(new Quote(utc.Ticks, utc, eurPrice, source, (maxAge ?? MaxAge).Ticks));
        _sorted = null;
        return this;
    }

    public PriceLookup? Find(Guid assetId, DateTimeOffset at)
    {
        // OrderBy ist stabil: Bei gleichem Zeitpunkt bleibt die Reihenfolge des Hinzufügens erhalten.
        var sorted = _sorted ??= _added.ToDictionary(kv => kv.Key, kv => kv.Value.OrderBy(q => q.Ticks).ToArray());
        if (!sorted.TryGetValue(assetId, out var quotes)) return null;

        // Binäre Suche nach dem letzten Kurs mit Zeitpunkt <= at.
        var ticks = at.UtcTicks;
        var (low, high) = (0, quotes.Length);
        while (low < high)
        {
            var mid = (low + high) / 2;
            if (quotes[mid].Ticks <= ticks) low = mid + 1;
            else high = mid;
        }

        // Ein Kurs für genau eine frühere Buchung verdeckt die Kurse davor nicht.
        while (low > 0 && quotes[low - 1] is { MaxAge: 0 } only && only.Ticks != ticks) low--;
        if (low == 0) return null;
        var q = quotes[low - 1];
        return ticks - q.Ticks <= q.MaxAge ? new PriceLookup(q.Price, q.Source, q.At) : null;
    }
}
