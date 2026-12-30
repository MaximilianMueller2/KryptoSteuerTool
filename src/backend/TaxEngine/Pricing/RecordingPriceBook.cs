namespace KryptoSteuer.TaxEngine.Pricing;

/// <summary>Eine verwendete Bewertung: für welchen Zeitpunkt, welcher Kurs, aus welcher Quelle und von wann der Kurs stammt.</summary>
public sealed record PriceUse(Guid AssetId, DateTimeOffset UsedForUtc, decimal EurPrice, string Source, DateTimeOffset? QuotedAtUtc);

/// <summary>Hält jede erfolgreiche Kursabfrage fest, damit der Bericht einen Kursnachweis enthalten kann. Ändert keine Ergebnisse.</summary>
public sealed class RecordingPriceBook(IPriceBook inner) : IPriceBook
{
    private readonly List<PriceUse> _uses = [];

    public IReadOnlyList<PriceUse> Uses => _uses;

    /// <summary>Dieselben Kurse ohne Aufzeichnung, für Abfragen, die nicht zur Steuerberechnung gehören.</summary>
    public IPriceBook Unrecorded => inner;

    public PriceLookup? Find(Guid assetId, DateTimeOffset at)
    {
        var price = inner.Find(assetId, at);
        if (price is not null) _uses.Add(new PriceUse(assetId, at, price.EurPrice, price.Source, price.QuotedAtUtc));
        return price;
    }
}
