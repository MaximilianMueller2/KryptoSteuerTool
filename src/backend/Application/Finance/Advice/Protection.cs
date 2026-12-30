namespace KryptoSteuer.Application.Finance.Advice;

public enum CoverKind { Liability, Disability, TermLife, Health, Building, Car, Household }

public enum CoverState { Has, Missing, Unknown }

/// <param name="Stated">Eigene Angabe, sonst aus den Umsätzen oder unbekannt.</param>
/// <param name="Seen">Letzter erkannter Beitrag.</param>
/// <param name="PerYear">In den letzten zwölf Monaten bezahlt; <c>null</c> ohne erkannten Beitrag.</param>
public sealed record Cover(CoverKind Kind, CoverState State, bool Stated, DateOnly? Seen, decimal? PerYear);

/// <summary>Kleine Zusatzversicherung, etwa für Handy oder Brille.</summary>
public sealed record SmallCover(string Name, decimal PerYear);

/// <param name="Covers">Die sieben verbreitetsten Arten, für alle gleich; ob jemand sie braucht, sagt die App nicht.</param>
/// <param name="PerYear">Alle Versicherungsbeiträge der letzten zwölf Monate.</param>
/// <param name="Debts">Kredite mit Zins und Rate.</param>
public sealed record ProtectionView(IReadOnlyList<Cover> Covers, IReadOnlyList<SmallCover> Small, decimal PerYear, IReadOnlyList<OpenDebt> Debts);

/// <summary>
/// Welche Versicherungen bezahlt werden. Erkannt werden Beiträge am Text der Umsätze; fehlt einer, heißt das nie „nicht versichert“, denn vieles läuft über Arbeitgeber, Familie oder ein
/// anderes Konto. Reine Funktion ohne Urteil: Eine Beratung zu Versicherungen braucht eine Erlaubnis (§ 34d GewO).
/// </summary>
public static class Protection
{
    /// <summary>Der erste Treffer gilt: Die Kfz-Haftpflicht steht vor der privaten.</summary>
    private static readonly (CoverKind Kind, string[] Words)[] Known =
    [
        (CoverKind.Car, ["KFZ VERS", "KFZVERS", "KFZ HAFT", "KRAFTFAHRT", "AUTOVERSICHERUNG", "KFZ BEITRAG", "MOTORRADVERS"]), (CoverKind.Disability, ["BERUFSUNF", "DIENSTUNF", "ERWERBSUNF", "GRUNDFAEHIGKEIT"]),
        (CoverKind.TermLife, ["RISIKOLEBEN", "RISIKO LEBEN", "RISIKOLV"]), (CoverKind.Building, ["WOHNGEBAEUDE", "GEBAEUDEVERS"]), (CoverKind.Household, ["HAUSRAT"]),
        (CoverKind.Health, ["KRANKENVERS", "KRANKENKASSE"]), (CoverKind.Liability, ["HAFTPFLICHT"]),
    ];

    private static readonly string[] SmallWords = ["HANDYVERS", "HANDYSCHUTZ", "GERAETESCHUTZ", "GERAETEVERS", "BRILLENVERS", "GARANTIEVERLAENGERUNG", "STERBEGELD", "INSASSENUNFALL", "REISEGEPAECK", "KARTENSCHUTZ"];

    public static ProtectionView Of(SpendingView view, AdviceNotes notes, IReadOnlyList<OpenDebt> debts)
    {
        var since = view.KnownUntil.AddYears(-1);
        var (found, small, all) = (new Dictionary<CoverKind, (DateOnly Seen, decimal Sum)>(), new Dictionary<string, decimal>(), 0m);
        foreach (var (payment, category, _) in view.Known.Where(k => k.Payment.Day > since && Categorizer.IsSpending(k.Category)))
        {
            var text = Merchants.Plain($"{payment.Merchant} {payment.Purpose}");
            if (SmallWords.Any(w => text.Contains(w, StringComparison.Ordinal)))
            {
                var name = Merchants.NameOf(payment) ?? "Zusatzversicherung";
                small[name] = small.GetValueOrDefault(name) - payment.Amount;
            }
            else if (Known.Where(k => k.Words.Any(w => text.Contains(w, StringComparison.Ordinal))).Select(k => (CoverKind?)k.Kind).FirstOrDefault() is { } known)
                found[known] = found.TryGetValue(known, out var before) ? (before.Seen > payment.Day ? before.Seen : payment.Day, before.Sum - payment.Amount) : (payment.Day, -payment.Amount);
            else if (category != PaymentCategory.Insurance) continue;
            all -= payment.Amount;
        }

        return new([.. Enum.GetValues<CoverKind>().Select(kind =>
        {
            var seen = found.TryGetValue(kind, out var f) && f.Sum > 0 ? ((DateOnly Seen, decimal Sum)?)f : null;
            bool? stated = notes.Covers?.TryGetValue(kind, out var has) == true ? has : null;
            var state = stated switch { true => CoverState.Has, false => CoverState.Missing, null => seen is null ? CoverState.Unknown : CoverState.Has };
            return new Cover(kind, state, stated is not null, seen?.Seen, seen?.Sum);
        })], [.. small.Where(s => s.Value > 0).OrderByDescending(s => s.Value).Select(s => new SmallCover(s.Key, s.Value))], Math.Max(0m, all), debts);
    }
}
