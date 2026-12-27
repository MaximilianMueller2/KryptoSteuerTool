namespace KryptoSteuer.Application.Coins;

/// <summary>Zahlen, die sich laufend ändern. Fehlende Werte sind <c>null</c>, nie 0.</summary>
/// <param name="Rank">Platz nach Marktwert.</param>
/// <param name="Change24h">Veränderung in Prozent.</param>
/// <param name="FromHigh">Abstand zum bisher höchsten Kurs in Prozent, negativ.</param>
/// <param name="Circulating">Coins im Umlauf.</param>
/// <param name="TotalSupply">Alle bereits erzeugten Coins, auch gesperrte.</param>
/// <param name="MaxSupply">Mehr Coins wird es nach heutigen Regeln nie geben; <c>null</c> auch, wenn es keine Grenze gibt.</param>
public sealed record CoinFacts(
    decimal PriceEur, decimal? MarketCapEur, int? Rank, decimal? VolumeEur, double? Change24h, double? Change1y, double? FromHigh, DateOnly? HighOn,
    decimal? Circulating, decimal? TotalSupply, decimal? MaxSupply, DateTimeOffset AtUtc);

/// <summary>Kurze Angaben zu einem Coin ohne eigenen Steckbrief, unverändert von CoinGecko und deshalb meist englisch.</summary>
public sealed record CoinBrief(string Name, string? About, IReadOnlyList<string> Categories, string? Website, int? Since);

public interface ICoinFactSource
{
    /// <returns>Aktuelle Zahlen je Name bei CoinGecko; unbekannte Coins fehlen, bei einer Störung kommt der letzte Stand, solange er höchstens einen Tag alt ist.</returns>
    Task<IReadOnlyDictionary<string, CoinFacts>> FactsAsync(IReadOnlyCollection<string> ids, CancellationToken cancellationToken);

    /// <returns><c>null</c>, wenn der Coin nicht eindeutig zu finden oder die Quelle nicht erreichbar ist.</returns>
    Task<(string Id, CoinBrief Brief)?> FindAsync(string symbol, CancellationToken cancellationToken);
}

public sealed record CoinRating(CoinAspect Aspect, int? Value);

/// <summary>Ein Coin in der Übersicht.</summary>
public sealed record CoinCard(string Symbol, string Name, IReadOnlyList<string> Aliases, CoinGroup Group, int Since, string Summary, IReadOnlyList<CoinRating> Scores, CoinFacts? Facts);

/// <summary>Alles zu einem Coin: entweder ein eigener Steckbrief oder ersatzweise die Beschreibung von CoinGecko.</summary>
public sealed record CoinSheet(string Symbol, CoinProfile? Profile, CoinBrief? Brief, CoinFacts? Facts);

public sealed class CoinService(ICoinFactSource source)
{
    public async Task<IReadOnlyList<CoinCard>> ListAsync(CancellationToken cancellationToken)
    {
        var facts = await source.FactsAsync([.. CoinProfiles.All.Select(p => p.Id)], cancellationToken);
        return [.. CoinProfiles.All.Select(p => new CoinCard(p.Symbol, p.Name, p.Aliases, p.Group, p.Since, p.Summary, [.. p.Scores.Select(s => new CoinRating(s.Aspect, s.Value))], facts.GetValueOrDefault(p.Id)))];
    }

    public async Task<CoinSheet?> GetAsync(string symbol, CancellationToken cancellationToken)
    {
        if (CoinProfiles.Of(symbol) is { } p) return new(p.Symbol, p, null, (await source.FactsAsync([p.Id], cancellationToken)).GetValueOrDefault(p.Id));
        if (await source.FindAsync(symbol.ToUpperInvariant(), cancellationToken) is not var (id, brief)) return null;
        return new(symbol.ToUpperInvariant(), null, brief, (await source.FactsAsync([id], cancellationToken)).GetValueOrDefault(id));
    }
}
