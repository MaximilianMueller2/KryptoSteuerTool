namespace KryptoSteuer.Application.TaxReturns.Wages;

/// <summary>Übernimmt die Summen der Lohnbelege in die Angaben der Steuererklärung.</summary>
public static class WageInputs
{
    /// <summary>Leere Felder kommen aus den Belegen; was der Nutzer selbst eingetragen hat, bleibt.</summary>
    public static ReturnInputs Fill(ReturnInputs own, IReadOnlyDictionary<WageField, decimal> values)
    {
        decimal? V(decimal? mine, WageField f) => mine ?? (values.TryGetValue(f, out var v) ? Math.Max(0m, v) : null);
        return own with
        {
            GrossWage = V(own.GrossWage, WageField.GrossWage), WageTax = V(own.WageTax, WageField.WageTax), WageSoli = V(own.WageSoli, WageField.WageSoli),
            WageChurchTax = V(own.WageChurchTax, WageField.WageChurchTax), PensionEmployee = V(own.PensionEmployee, WageField.PensionEmployee),
            HealthEmployee = V(own.HealthEmployee, WageField.HealthEmployee), CareEmployee = V(own.CareEmployee, WageField.CareEmployee),
            UnemploymentEmployee = V(own.UnemploymentEmployee, WageField.UnemploymentEmployee), PensionEmployer = V(own.PensionEmployer, WageField.PensionEmployer),
            WageReplacement = V(own.WageReplacement, WageField.WageReplacement), CommuteTaxFree = V(own.CommuteTaxFree, WageField.CommuteTaxFree),
            CommuteFlatTaxed = V(own.CommuteFlatTaxed, WageField.CommuteFlatTaxed), HealthSubsidy = V(own.HealthSubsidy, WageField.HealthSubsidy),
            CareSubsidy = V(own.CareSubsidy, WageField.CareSubsidy),
        };
    }

    /// <summary>Was an den Lohnbelegen noch offen ist. Fehlende Monate eines abgelaufenen Jahres machen die Beträge falsch, deshalb ein Fehler.</summary>
    public static IEnumerable<ReturnCheck> Checks(int year, ReturnInputs own, WageView wages, DateOnly today)
    {
        if (wages.Values.Count > 0 && own.GrossWage is null && wages.Missing.Count > 0)
        {
            var text = $"Für {WageYear.MonthList(wages.Missing)} fehlt noch die Gehaltsabrechnung. Lohn und Steuern sind bis dahin zu niedrig.";
            yield return new ReturnCheck(year < today.Year ? CheckSeverity.Error : CheckSeverity.Info, text, "inputs", "wages");
        }

        var open = wages.Unrecognised.Where(f => !HasOwn(own, f)).Select(WageFields.Label).ToList();
        if (open.Count > 0) yield return new ReturnCheck(CheckSeverity.Error, $"Auf deinen Lohnbelegen nicht erkannt: {string.Join(", ", open)}. Bitte selbst eintragen.", "inputs", "wages");
        if (wages.Documents.Count(d => d.Used && d.Entries.Any(e => e.Scanned && !e.Corrected)) is > 0 and var scanned)
            yield return new ReturnCheck(CheckSeverity.Error, scanned == 1 ? "Ein Lohnbeleg stammt aus einem Bild. Bitte seine Beträge vergleichen und speichern." : $"{scanned} Lohnbelege stammen aus Bildern. Bitte ihre Beträge vergleichen und speichern.", "inputs", "wages");
        if (wages.Documents.Where(d => d.Used).SelectMany(d => d.Entries).Count(e => e.NeedsReview && !e.Scanned) is > 0 and var n)
            yield return new ReturnCheck(CheckSeverity.Warning, n == 1 ? "Ein Lohnbeleg passt rechnerisch nicht. Bitte einmal vergleichen." : $"{n} Lohnbelege passen rechnerisch nicht. Bitte einmal vergleichen.", "inputs", "wages");
        if (wages.Documents.Count(d => d.Used && d.Entries.Count == 0) is > 0 and var unread)
            yield return new ReturnCheck(CheckSeverity.Warning, unread == 1 ? "Einen Lohnbeleg konnte die App nicht lesen. Trage seine Beträge ein oder entferne ihn." : $"{unread} Lohnbelege konnte die App nicht lesen. Trage ihre Beträge ein oder entferne sie.", "inputs", "wages");
        foreach (var note in wages.Notes) yield return new ReturnCheck(CheckSeverity.Info, note, "inputs", "wages");
    }

    private static bool HasOwn(ReturnInputs own, WageField f) => f switch
    {
        WageField.GrossWage => own.GrossWage, WageField.WageTax => own.WageTax, WageField.WageSoli => own.WageSoli, WageField.WageChurchTax => own.WageChurchTax,
        WageField.PensionEmployee => own.PensionEmployee, WageField.HealthEmployee => own.HealthEmployee, WageField.CareEmployee => own.CareEmployee,
        WageField.UnemploymentEmployee => own.UnemploymentEmployee, _ => 0m,
    } is not null;
}
