using System.Text.RegularExpressions;
using C = KryptoSteuer.Application.Finance.PaymentCategory;

namespace KryptoSteuer.Application.Finance;

/// <summary>
/// Von einem Menschen geliehenes Geld: Der Eingang ist kein Einkommen, und die Raten enden, wenn alles zurückgezahlt ist. Erkannt an der Angabe des Nutzers, am Zweck oder am Muster „viel auf einmal, danach in Teilen zurück“.
/// </summary>
internal static partial class Lending
{
    /// <summary>Ab hier ist ein einzelner Eingang so groß, dass er geliehen sein kann; beim Bezugswert von <see cref="Yardstick"/>.</summary>
    private const decimal LeastLent = 500m;
    /// <summary>Mehr als das Geliehene samt Zinsen zahlt niemand zurück, und was viel weniger ist, hat wohl einen anderen Grund.</summary>
    private const decimal MostBack = 1.3m, LeastBack = 0.25m, LeastPart = 0.05m;
    /// <summary>Raten unterscheiden sich um die Zinsen.</summary>
    private const decimal Alike = 0.1m;
    /// <summary>Wer öfter überweist, verleiht nicht, sondern beteiligt sich, etwa an der Miete.</summary>
    private const int MostGifts = 3;

    public static IReadOnlyList<(Payment Payment, C Category, CategoryBasis Basis)> Apply(IReadOnlyList<(Payment Payment, C Category, CategoryBasis Basis)> known, People people, Yardstick yardstick)
    {
        List<(Payment, C, CategoryBasis)>? result = null;
        foreach (var person in Enumerable.Range(0, known.Count).Where(i => people.Has(known[i].Payment)).GroupBy(i => Merchants.ShopOf(known[i].Payment)!.Key))
        {
            var all = person.OrderBy(i => known[i].Payment.Day).ThenByDescending(i => known[i].Payment.Amount).ToList();
            var (got, paid) = (all.Where(i => known[i].Payment.Amount > 0).ToList(), all.Where(i => known[i].Payment.Amount < 0).ToList());
            var stated = all.Where(i => known[i].Category is C.Repayment or C.Borrowed).ToList();
            var named = all.Where(i => !IsOwnWord(known[i].Basis) && !MainAccount.IsWage(known[i].Payment) && Loan().IsMatch(Merchants.Plain(known[i].Payment.Purpose ?? ""))).ToList();
            var (lent, back) = (stated.Concat(named).Where(got.Contains).ToHashSet(), stated.Concat(named).Where(paid.Contains).ToHashSet());
            if (lent.Count == 0 && back.Count > 0)
            {
                // Der Nutzer nennt eine Rate; das Geliehene kam vorher auf einmal.
                var (last, most) = (back.Max(i => known[i].Payment.Day), back.Max(i => -known[i].Payment.Amount));
                var before = got.Where(i => known[i].Payment.Day <= last && known[i].Payment.Amount >= most / 2m && !IsOwnWord(known[i].Basis)).ToList();
                if (before.Count <= MostGifts) lent.UnionWith(before);
            }
            else if (lent.Count == 0 && got.Count is > 0 and <= MostGifts && got.MaxBy(i => known[i].Payment.Amount) is var large && known[large].Payment.Amount >= yardstick.Of(LeastLent) && !IsOwnWord(known[large].Basis))
            {
                var parts = paid.Where(i => known[i].Category == C.Unknown && known[i].Payment.Day > known[large].Payment.Day && -known[i].Payment.Amount >= LeastPart * known[large].Payment.Amount).ToList();
                var share = -parts.Sum(i => known[i].Payment.Amount) / known[large].Payment.Amount;
                if (share is >= LeastBack and <= MostBack) (lent, back) = ([large], [.. parts]);
            }

            if (lent.Count == 0 && back.Count == 0) continue;
            // Kam das Geld vor den ersten bekannten Umsätzen, zeigen nur ähnliche Beträge die übrigen Raten.
            if (lent.Count == 0)
                back.UnionWith(paid.Where(i => known[i].Category == C.Unknown && string.IsNullOrWhiteSpace(known[i].Payment.Purpose) && back.Any(b => Math.Abs(known[b].Payment.Amount - known[i].Payment.Amount) <= Alike * -known[b].Payment.Amount)).ToList());
            if (lent.Count > 0)
            {
                // Weitere Zahlungen ohne Zweck an denselben Menschen, solange noch etwas offen ist, sind Raten oder Zinsen.
                var (first, open) = (lent.Min(i => known[i].Payment.Day), MostBack * lent.Sum(i => known[i].Payment.Amount) + back.Sum(i => known[i].Payment.Amount));
                foreach (var i in paid.Where(i => known[i].Category == C.Unknown && !back.Contains(i) && known[i].Payment.Day >= first && string.IsNullOrWhiteSpace(known[i].Payment.Purpose)))
                    if ((open += known[i].Payment.Amount) >= 0m) back.Add(i);
            }

            result ??= [.. known];
            // Eine Regel für alles mit diesem Menschen meint beide Richtungen: herein geliehen, hinaus zurückgezahlt.
            foreach (var i in lent.Concat(back))
                result[i] = (known[i].Payment, lent.Contains(i) ? C.Borrowed : C.Repayment, IsOwnWord(known[i].Basis) ? known[i].Basis : named.Contains(i) ? CategoryBasis.Name : CategoryBasis.Likely);
        }

        return result ?? known;
    }

    /// <summary>Raten laufen nur, bis das Geliehene zurückgezahlt ist. Ist nicht bekannt, wie viel es war, bleibt das Ende offen.</summary>
    public static IReadOnlyList<RegularPayment> Bounded(IReadOnlyList<RegularPayment> regular, IReadOnlyList<(Payment Payment, C Category, CategoryBasis Basis)> known, DateOnly until)
    {
        if (!regular.Any(r => r is { Category: C.Repayment, Amount: < 0 })) return regular;
        var shops = known.Where(k => k.Category is C.Borrowed or C.Repayment && k.Payment.Day <= until).ToLookup(k => Merchants.ShopOf(k.Payment)?.Key ?? "");
        return [.. regular.Select(r =>
        {
            if (r is not { Category: C.Repayment, Amount: < 0 } || shops.FirstOrDefault(s => s.Any(k => r.PaymentIds.Contains(k.Payment.Id))) is not { } lender) return r;
            var lent = lender.Where(k => k.Category == C.Borrowed).Sum(k => k.Payment.Amount);
            if (lent <= 0m) return r;
            var left = (int)Math.Ceiling(Math.Max(0m, lent + lender.Where(k => k.Category == C.Repayment).Sum(k => k.Payment.Amount)) / -r.Amount);
            return r with { Left = left, Ended = r.Ended || left == 0 };
        })];
    }

    private static bool IsOwnWord(CategoryBasis basis) => basis is CategoryBasis.ThisPayment or CategoryBasis.Merchant;

    [GeneratedRegex(@"\b(PRIVATDARLEHEN|PRIVATKREDIT|DARLEHEN|DARLEHENS\w*|KREDIT|KREDITRATE|GELIEHEN|GELIEHENES|AUSGELIEHEN|LEIHGABE|SCHULDEN|TILGUNG|RUECKZAHLUNG|LOAN|BORROWED|REPAYMENT)\b", RegexOptions.CultureInvariant)]
    private static partial Regex Loan();
}
