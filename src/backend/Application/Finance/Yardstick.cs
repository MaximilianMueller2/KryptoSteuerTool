namespace KryptoSteuer.Application.Finance;

/// <summary>
/// Was für diesen Haushalt viel oder wenig Geld ist. 100 € sind bei 900 € Einkommen eine große Ausgabe und bei 9.000 € keine; feste Beträge in Euro passen deshalb nur zu wenigen.
/// Die Grenzen im Code gelten bei <see cref="Reference"/> im Monat und wachsen oder schrumpfen mit dem eigenen Einkommen.
/// </summary>
/// <param name="Factor">Eigenes Einkommen im Verhältnis zu <see cref="Reference"/>.</param>
public readonly record struct Yardstick(decimal Factor)
{
    public const decimal Reference = 2_500m;
    /// <summary>Darüber hinaus sagt das Verhältnis nichts mehr: Auch bei sehr hohem Einkommen ist eine doppelte Rechnung über 300 € ein Fehler.</summary>
    private const decimal Lowest = 0.2m, Highest = 6m;
    private const int Months = 12;

    /// <summary>Ohne bekanntes Einkommen gilt der Bezugswert: Die Zahlungen einer Karte allein sagen nichts über den Haushalt.</summary>
    public static Yardstick Of(IReadOnlyList<SpendingMonth> months) => Of([.. months.Select(m => m.Income)]);

    /// <param name="incomes">Einkommen je Monat, auch leere.</param>
    internal static Yardstick Of(IReadOnlyList<decimal> incomes)
    {
        // Der erste und der laufende Monat sind selten vollständig.
        var whole = (incomes.Count > 2 ? incomes.Skip(1).SkipLast(1) : incomes).TakeLast(Months).ToList();
        if (whole.Count == 0) return new(1m);
        return whole.Average() is > 0m and var income ? new(Math.Clamp(income / Reference, Lowest, Highest)) : new(1m);
    }

    /// <summary>Glatter Betrag, der so viel bedeutet wie <paramref name="eur"/> beim Bezugswert.</summary>
    public decimal Of(decimal eur) => Rounded(eur * Factor);

    /// <summary>Wie <see cref="Of(decimal)"/>, aber nie mehr als <paramref name="eur"/>: Was gefunden ist, bleibt auch bei hohem Einkommen sichtbar.</summary>
    public decimal AtMost(decimal eur) => Math.Min(eur, Of(eur));

    /// <summary>Auf ganze Zehner oder Hunderter, damit eine Grenze lesbar bleibt: 187 € werden 190 €.</summary>
    private static decimal Rounded(decimal eur)
    {
        var step = eur >= 1_000m ? 100m : eur >= 100m ? 10m : eur >= 20m ? 5m : 1m;
        return Math.Max(1m, Math.Round(eur / step, MidpointRounding.AwayFromZero) * step);
    }
}
