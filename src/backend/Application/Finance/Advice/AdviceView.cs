namespace KryptoSteuer.Application.Finance.Advice;

/// <summary>Fahrplan, Bilanz, Versicherungen und Prüftermine. Reine Anzeige aus eigenen Zahlen, geht nie in Steuer oder Report ein und sagt nichts dazu, wie jemand sein Geld anlegen soll.</summary>
public sealed record AdviceView(CheckupView Checkup, BalanceView Balance, ProtectionView Protection, IReadOnlyList<Review> Reviews)
{
    /// <summary>Kontostände oder Kurse werden noch geladen; gleich noch einmal fragen.</summary>
    public bool Refreshing { get; init; }
}
