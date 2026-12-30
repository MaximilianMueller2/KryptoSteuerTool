namespace KryptoSteuer.TaxEngine.Securities;

/// <summary>Steuerliche Art eines Wertpapiers. Sie entscheidet über Verlusttopf, Teilfreistellung und Paragraf.</summary>
public enum SecurityKind
{
    /// <summary>Aktie (auch ADR): Verluste aus Verkäufen mindern nur Aktiengewinne (§ 20 Abs. 6 Satz 4 EStG).</summary>
    Stock,
    /// <summary>Fonds mit mehr als 50 % Aktien, 30 % bleiben steuerfrei (§ 20 Abs. 1 InvStG).</summary>
    EquityFund,
    /// <summary>Fonds mit mindestens 25 % Aktien, 15 % bleiben steuerfrei.</summary>
    MixedFund,
    PropertyFund,
    ForeignPropertyFund,
    /// <summary>Alle übrigen Fonds, z. B. Anleihen, Geldmarkt; ohne Teilfreistellung.</summary>
    OtherFund,
    /// <summary>Anleihe, ETN oder ETC ohne Anspruch auf Lieferung.</summary>
    Note,
    /// <summary>Optionsschein, Knock-out, Zertifikat.</summary>
    Derivative,
    /// <summary>ETC mit Anspruch auf Lieferung, z. B. von Gold: wie der Rohstoff selbst, § 23 EStG mit einem Jahr Haltefrist.</summary>
    DeliveryNote,
}

public enum SecurityMove
{
    /// <summary>Zugang mit bekanntem Kaufpreis; 0 bei einer Zuteilung ohne Kaufpreis.</summary>
    Buy,
    /// <summary>Verkauf, Rückzahlung oder wertlose Ausbuchung (Erlös 0).</summary>
    Sell,
    /// <summary>Zusätzliche Stücke desselben Papiers; Kaufpreis und Kauftag verteilen sich auf alle.</summary>
    Split,
    /// <summary>Aus einem Papier wird ein anderes, oder es zieht in ein anderes eigenes Depot um; Kaufpreis und Kauftag wandern mit.</summary>
    Exchange,
    /// <summary>Abgang ohne Verkauf, z. B. ein Geschenk.</summary>
    Remove,
    Distribution,
    Interest,
    TaxWithheld,
    TaxRefunded,
}

/// <summary>Eine Buchung im Depot, Beträge in EUR.</summary>
public sealed record SecurityBooking(Guid Id, Guid AccountId, DateTimeOffset AtUtc, SecurityMove Move)
{
    public Guid? AssetId { get; init; }
    public decimal Quantity { get; init; }
    /// <summary>Kaufpreis, Erlös oder Ertrag vor Gebühren und Steuern.</summary>
    public decimal AmountEur { get; init; }
    public decimal FeeEur { get; init; }
    /// <summary>Nur beim Umtausch: was dafür kam.</summary>
    public Guid? ToAssetId { get; init; }
    public decimal ToQuantity { get; init; }
    /// <summary>Nur beim Umzug: das andere eigene Depot.</summary>
    public Guid? ToAccountId { get; init; }
}

/// <summary>Erster und letzter Rücknahmepreis eines Fondsanteils im Kalenderjahr (§ 18 Abs. 1 InvStG).</summary>
public sealed record FundPrice(Guid AssetId, int Year, decimal Start, decimal End);

/// <param name="ThroughYear">Letztes Jahr, das gerechnet wird; spätere Buchungen zählen nicht.</param>
public sealed record SecurityInput(IReadOnlyList<SecurityBooking> Bookings, IReadOnlyDictionary<Guid, SecurityKind> Kinds, int ThroughYear)
{
    public IReadOnlyDictionary<(Guid AssetId, int Year), FundPrice> FundPrices { get; init; } = new Dictionary<(Guid, int), FundPrice>();
    /// <summary>Vorabpauschale eines Jahres laut Abrechnung des Brokers, vor Teilfreistellung; geht der eigenen Rechnung vor.</summary>
    public IReadOnlyDictionary<(Guid AccountId, Guid AssetId, int Year), decimal> StatedAdvances { get; init; } = new Dictionary<(Guid, Guid, int), decimal>();
}

/// <summary>Warum sich ein Gewinn nicht ausrechnen lässt.</summary>
public enum SecurityGap { MissingPurchase, FundBefore2018 }

/// <summary>Verkaufter Teil eines Kaufs. Der Gewinn steht vor der Teilfreistellung, so wie ihn die Anlage KAP-INV verlangt.</summary>
public sealed record SecurityDisposal(
    Guid BookingId, Guid AccountId, Guid AssetId, SecurityKind Kind, DateOnly? AcquiredOn, DateOnly DisposedOn, decimal Quantity,
    decimal ProceedsEur, decimal FeeEur, decimal? CostEur, decimal AdvanceEur, decimal? GainEur, int TaxYear, bool TaxFree, bool AdvanceMissing, SecurityGap? Gap);

public enum SecurityIncomeType { Distribution, Interest, Advance }

public sealed record SecurityIncome(Guid? BookingId, Guid AccountId, Guid? AssetId, SecurityKind? Kind, DateOnly On, SecurityIncomeType Type, decimal AmountEur);

/// <summary>Fonds, für den zum Rechnen der Vorabpauschale eines Jahres die Preise fehlen.</summary>
public sealed record MissingFundPrice(Guid AccountId, Guid AssetId, int Year, decimal Quantity);

public sealed record SecurityHolding(Guid AccountId, Guid AssetId, decimal Quantity, decimal? CostEur);

/// <summary>Erträge einer Fondsart vor Teilfreistellung.</summary>
public sealed record FundYear(SecurityKind Kind, decimal Distributions, decimal Advance, decimal Gains, decimal Losses)
{
    public decimal Total => Distributions + Advance + Gains - Losses;
    public decimal Taxable => Total * (1m - SecurityRules.ExemptShare(Kind));
}

/// <summary>Ein Konto in einem Jahr. Verluste sind positive Beträge.</summary>
public sealed record SecurityYear(Guid AccountId, int Year)
{
    public decimal Dividends { get; init; }
    public decimal Interest { get; init; }
    public decimal StockGains { get; init; }
    public decimal StockLosses { get; init; }
    /// <summary>Gewinne und Verluste aus Anleihen, Zertifikaten und Ähnlichem.</summary>
    public decimal OtherGains { get; init; }
    public decimal OtherLosses { get; init; }
    public IReadOnlyList<FundYear> Funds { get; init; } = [];
    /// <summary>Ergebnis aus Papieren mit Lieferanspruch innerhalb eines Jahres (§ 23 EStG), nicht in den Kapitalerträgen enthalten.</summary>
    public decimal PrivateSales { get; init; }
    public decimal TaxWithheld { get; init; }
    public decimal TaxRefunded { get; init; }
    /// <summary>Verkäufe, deren Gewinn unbekannt ist und deshalb fehlt.</summary>
    public int Unknown { get; init; }

    public decimal StockLossIn { get; init; }
    public decimal OtherLossIn { get; init; }
    /// <summary>Kapitalerträge nach Verlustverrechnung und Teilfreistellung, vor Sparer-Pauschbetrag (wie Zeile 7 der Anlage KAP).</summary>
    public decimal Income { get; init; }
    /// <summary>Darin enthaltene Aktiengewinne (wie Zeile 8).</summary>
    public decimal StockGainsWithin { get; init; }
    public decimal OtherLossOut { get; init; }
    public decimal StockLossOut { get; init; }
}

public sealed record SecurityResult(
    IReadOnlyList<SecurityDisposal> Disposals, IReadOnlyList<SecurityIncome> Incomes, IReadOnlyList<SecurityYear> Years,
    IReadOnlyList<SecurityHolding> Holdings, IReadOnlyList<MissingFundPrice> MissingPrices);
