namespace KryptoSteuer.TaxEngine.IncomeTax;

/// <summary>Merkzeichen im Schwerbehindertenausweis, soweit sie die Pauschbeträge ändern.</summary>
/// <remarks><see cref="Helpless"/> steht für H, Bl und TBl; Pflegegrad 4 und 5 sind gleichgestellt (§ 65 Abs. 2 EStDV).</remarks>
public enum DisabilityMark { None, Walking, SevereWalking, Helpless }

/// <summary>Behinderung einer Person mit den Pauschbeträgen nach § 33b Abs. 3 und § 33 Abs. 2a EStG.</summary>
public sealed record Disability(int Grade, DisabilityMark Mark = DisabilityMark.None)
{
    public decimal Allowance => Mark == DisabilityMark.Helpless ? 7400m : Grade switch
    {
        >= 100 => 2840m, >= 90 => 2460m, >= 80 => 2120m, >= 70 => 1780m, >= 60 => 1440m, >= 50 => 1140m, >= 40 => 860m, >= 30 => 620m, >= 20 => 384m, _ => 0m,
    };

    /// <summary>Fahrtkostenpauschale; sie zählt erst über der zumutbaren Belastung.</summary>
    public decimal Travel => Mark is DisabilityMark.SevereWalking or DisabilityMark.Helpless ? 4500m : Grade >= 80 || (Grade >= 70 && Mark == DisabilityMark.Walking) ? 900m : 0m;
}

/// <summary>Ein Kind, für das es Kindergeld oder Freibeträge gibt.</summary>
public sealed record ChildInput
{
    public required DateOnly Born { get; init; }
    /// <summary>Monate mit Anspruch im Jahr.</summary>
    public required int Months { get; init; }
    /// <summary>1 = halber Freibetrag (der andere Elternteil hat die andere Hälfte), 2 = voller Freibetrag.</summary>
    public required int Parts { get; init; }
    public decimal Childcare { get; init; }
    public decimal SchoolFees { get; init; }
    /// <summary>Monate, in denen ein volljähriges Kind in Ausbildung auswärts wohnt (§ 33a Abs. 2 EStG).</summary>
    public int AwayMonths { get; init; }
    public Disability? Disability { get; init; }

    internal bool Shared => Parts == 1;
    /// <summary>Beträge, die ohne zumutbare Belastung zählen.</summary>
    internal decimal LumpSums => ((100m * AwayMonths) + (Disability?.Allowance ?? 0m)) * Parts / 2m;
    internal decimal Travel => (Disability?.Travel ?? 0m) * Parts / 2m;
}
