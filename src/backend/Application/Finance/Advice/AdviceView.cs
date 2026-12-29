namespace KryptoSteuer.Application.Finance.Advice;

/// <summary>Alles, was der Finanzberater zeigt. Reine Anzeige, geht nie in Steuer oder Report ein.</summary>
public sealed record AdviceView(CheckupView Checkup, BalanceView Balance, ProtectionView Protection, InvestingView Investing, IReadOnlyList<Review> Reviews)
{
    /// <summary>Kontostände oder Kurse werden noch geladen; gleich noch einmal fragen.</summary>
    public bool Refreshing { get; init; }
}
