namespace KryptoSteuer.Domain.Ledger;

/// <summary>Tageswert einer Marktreihe für die Anzeige (Bitcoin-Kurs, Fear &amp; Greed, Leitzins). Geht nicht in die Steuer ein.</summary>
public sealed class MarketSeriesPoint
{
    public required string Series { get; init; }
    public required DateOnly Day { get; init; }
    public decimal Value { get; set; }
}
