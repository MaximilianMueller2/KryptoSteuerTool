namespace KryptoSteuer.Application.Wealth;

/// <param name="Remaining">Restschuld am gefragten Tag.</param>
/// <param name="PaidOffOn">Tag der letzten Rate.</param>
/// <param name="InterestLeft">Zinsen, die bis dahin noch anfallen.</param>
public sealed record LoanState(decimal Remaining, DateOnly PaidOffOn, decimal InterestLeft);

/// <summary>
/// Restschuld eines Kredits mit gleichbleibender Monatsrate: Jeden Monat kommt ein Zwölftel des Sollzinses dazu, dann geht die Rate ab. Sondertilgungen und Zinswechsel kennt die Rechnung nicht; dann trägt man den neuen Stand ein.
/// Reine Funktion.
/// </summary>
public static class LoanPlan
{
    /// <summary>Länger läuft kein Kredit; eine Rate knapp über den Zinsen ergäbe sonst Jahrhunderte.</summary>
    private const int MaxMonths = 1200;

    /// <summary>Ob die Rate den Kredit überhaupt tilgt.</summary>
    public static bool Repays(decimal remaining, decimal rate, decimal payment) => payment > 0 && Run(remaining, default, rate, payment).Any(s => s.Remaining <= 0);

    /// <param name="valuedOn">Tag, für den <paramref name="remaining"/> gilt; die erste Rate folgt einen Monat später.</param>
    public static LoanState At(decimal remaining, DateOnly valuedOn, decimal rate, decimal payment, DateOnly today)
    {
        var (now, end, interest) = (remaining, valuedOn, 0m);
        foreach (var step in Run(remaining, valuedOn, rate, payment))
        {
            if (step.Day <= today) now = step.Remaining;
            else interest += step.Interest;
            end = step.Day;
        }

        return new(now, end, interest);
    }

    private static IEnumerable<(DateOnly Day, decimal Remaining, decimal Interest)> Run(decimal remaining, DateOnly from, decimal rate, decimal payment)
    {
        for (var month = 1; month <= MaxMonths && remaining > 0; month++)
        {
            // Banken buchen Zinsen auf den Cent.
            var interest = Math.Round(remaining * rate / 1200m, 2, MidpointRounding.AwayFromZero);
            remaining = Math.Max(0m, remaining + interest - payment);
            yield return (from.AddMonths(month), remaining, interest);
        }
    }
}
