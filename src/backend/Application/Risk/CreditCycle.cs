namespace KryptoSteuer.Application.Risk;

/// <summary>Kredit im Verhältnis zur Wirtschaftsleistung, gerechnet wie bei der Bank für Internationalen Zahlungsausgleich (BIZ). Reine Funktionen.</summary>
public static class CreditCycle
{
    /// <summary>Glättung der BIZ für Quartalswerte.</summary>
    private const double Smoothing = 400_000;

    /// <summary>Zehn Jahre Vorgeschichte, wie bei der BIZ.</summary>
    private const int Least = 40;

    /// <summary>Übliche Restlaufzeit in der Rechnung der BIZ.</summary>
    private const double Years = 18;

    /// <summary>Credit-to-GDP Gap: Abstand zum langfristigen Trend in Prozentpunkten. Jeder Trend kennt nur die Quartale bis dahin.</summary>
    public static double?[] Gap(IReadOnlyList<double> ratio) => [.. ratio.Select((v, i) => i + 1 < Least ? (double?)null : v - TrendEnd(ratio, i + 1))];

    /// <summary>Anteil des Einkommens für Zins und Tilgung, in Prozent.</summary>
    /// <param name="debt">Schulden in Prozent der Wirtschaftsleistung.</param>
    /// <param name="interest">Zinssatz als Anteil.</param>
    public static double Service(double debt, double interest) => interest <= 0 ? debt / Years : debt * interest / (1 - Math.Pow(1 + interest, -Years));

    /// <summary>
    /// Letzter Wert des Hodrick-Prescott-Trends der ersten <paramref name="n"/> Werte. Löst (I + λ·D'D)·x = y; die Matrix hat nur zwei Nebendiagonalen.
    /// </summary>
    private static double TrendEnd(IReadOnlyList<double> y, int n)
    {
        double[] d = new double[n], e = new double[n], f = new double[n], z = new double[n];
        for (var i = 0; i < n; i++)
        {
            // D'D: Summe über alle zweiten Differenzen (1, −2, 1), an denen das Element beteiligt ist.
            var main = 1 + Smoothing * ((i <= n - 3 ? 1 : 0) + (i >= 1 && i <= n - 2 ? 4 : 0) + (i >= 2 ? 1 : 0));
            var next = i <= n - 2 ? Smoothing * ((i <= n - 3 ? -2 : 0) + (i >= 1 ? -2 : 0)) : 0;
            var second = i <= n - 3 ? Smoothing : 0;
            var (before, two) = (i >= 1 ? i - 1 : -1, i >= 2 ? i - 2 : -1);
            d[i] = main - (before >= 0 ? e[before] * e[before] * d[before] : 0) - (two >= 0 ? f[two] * f[two] * d[two] : 0);
            e[i] = (next - (before >= 0 ? e[before] * f[before] * d[before] : 0)) / d[i];
            f[i] = second / d[i];
            z[i] = y[i] - (before >= 0 ? e[before] * z[before] : 0) - (two >= 0 ? f[two] * z[two] : 0);
        }

        return z[n - 1] / d[n - 1];
    }
}
