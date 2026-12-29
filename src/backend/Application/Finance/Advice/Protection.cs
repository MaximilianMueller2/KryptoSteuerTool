namespace KryptoSteuer.Application.Finance.Advice;

public enum CoverKind { Liability, Disability, TermLife, Health, Building, Car, Household }

/// <summary><see cref="Must"/>: Ohne sie droht der Ruin oder sie ist Pflicht. <see cref="Advised"/>: sichert das Einkommen. <see cref="Optional"/>: verkraftbarer Schaden.</summary>
public enum CoverNeed { Must, Advised, Optional }

public enum CoverState { Has, Missing, Unknown }

/// <param name="Stated">Eigene Angabe, sonst aus den Umsätzen oder unbekannt.</param>
/// <param name="Seen">Letzter erkannter Beitrag.</param>
/// <param name="PerYear">In den letzten zwölf Monaten bezahlt; <c>null</c> ohne erkannten Beitrag.</param>
public sealed record Cover(CoverKind Kind, CoverNeed Need, CoverState State, bool Stated, DateOnly? Seen, decimal? PerYear);

/// <summary>Kleine Zusatzversicherung, deren Schaden die meisten selbst tragen könnten.</summary>
public sealed record SmallCover(string Name, decimal PerYear);

/// <param name="Life"><c>null</c>, solange nichts angegeben ist; dann steht hier nur, was jeder braucht.</param>
/// <param name="PerYear">Alle Versicherungsbeiträge der letzten zwölf Monate.</param>
/// <param name="Debts">Kredite mit Zins und Rate.</param>
public sealed record ProtectionView(LifeFacts? Life, IReadOnlyList<Cover> Covers, IReadOnlyList<SmallCover> Small, decimal PerYear, IReadOnlyList<OpenDebt> Debts);

/// <summary>
/// Welche Versicherungen zur Lebenslage gehören und ob es sie gibt. Erkannt werden Beiträge am Text der Umsätze; fehlt einer, heißt das nie „nicht versichert“, denn vieles läuft über Arbeitgeber, Familie oder ein
/// anderes Konto. Reine Funktion, die Einstufung ist gesetzt.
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
            else if (Known.Where(k => k.Words.Any(w => text.Contains(w, StringComparison.Ordinal))).Select(k => (CoverKind?)k.Kind).FirstOrDefault() is { } kind)
                found[kind] = found.TryGetValue(kind, out var before) ? (before.Seen > payment.Day ? before.Seen : payment.Day, before.Sum - payment.Amount) : (payment.Day, -payment.Amount);
            else if (category != PaymentCategory.Insurance) continue;
            all -= payment.Amount;
        }

        return new(notes.Life, [.. Needs(notes.Life).Select(n =>
        {
            var seen = found.TryGetValue(n.Kind, out var f) && f.Sum > 0 ? ((DateOnly Seen, decimal Sum)?)f : null;
            bool? stated = notes.Covers?.TryGetValue(n.Kind, out var has) == true ? has : null;
            var state = stated switch { true => CoverState.Has, false => CoverState.Missing, null => seen is null ? CoverState.Unknown : CoverState.Has };
            return new Cover(n.Kind, n.Need, state, stated is not null, seen?.Seen, seen?.Sum);
        })], [.. small.Where(s => s.Value > 0).OrderByDescending(s => s.Value).Select(s => new SmallCover(s.Key, s.Value))], Math.Max(0m, all), debts);
    }

    private static IEnumerable<(CoverKind Kind, CoverNeed Need)> Needs(LifeFacts? life)
    {
        yield return (CoverKind.Liability, CoverNeed.Must);
        if (life is null) yield break;
        // Angestellte sind über den Arbeitgeber krankenversichert, da gibt es nichts zu prüfen.
        if (life.Work is WorkKind.SelfEmployed) yield return (CoverKind.Health, CoverNeed.Must);
        if (life.Car) yield return (CoverKind.Car, CoverNeed.Must);
        if (life.Home) yield return (CoverKind.Building, CoverNeed.Must);
        if (life.Dependants) yield return (CoverKind.TermLife, CoverNeed.Must);
        if (life.Work is not (WorkKind.Retired or WorkKind.None)) yield return (CoverKind.Disability, CoverNeed.Advised);
        yield return (CoverKind.Household, CoverNeed.Optional);
    }
}
