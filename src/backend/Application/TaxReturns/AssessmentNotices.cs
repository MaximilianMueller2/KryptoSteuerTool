using KryptoSteuer.TaxEngine.IncomeTax;

namespace KryptoSteuer.Application.TaxReturns;

/// <summary>Die eigenen Zahlen im Augenblick der Abgabe, so wie der Steuerbescheid sie nennt.</summary>
/// <param name="Joint">Gemeinsame Erklärung eines Paares: Die Beträge gelten für beide zusammen.</param>
public sealed record SubmittedFigures(decimal TaxableIncome, decimal IncomeTax, decimal Solidarity, decimal ChurchTax, decimal Refund, bool Joint = false)
{
    // Der Bescheid nennt das Einkommen nach den Kinderfreibeträgen und fasst die Steuer auf Kapitalerträge mit der Einkommensteuer zusammen.
    public static SubmittedFigures From(IncomeTaxEstimate e) =>
        new(Math.Max(0m, e.TaxableIncome + (e.TariffForCapital ? e.CapitalTaxable : 0m) - e.ChildAllowances), e.IncomeTax + e.CapitalTax, e.Solidarity, e.ChurchTax, e.Refund, e.Persons == 2);
}

/// <summary>Abgeschriebene Zahlen des Steuerbescheids. Leer heißt: nicht eingetragen, nie 0.</summary>
public sealed record AssessmentNotice
{
    public DateOnly? IssuedOn { get; init; }
    public decimal? TaxableIncome { get; init; }
    public decimal? IncomeTax { get; init; }
    public decimal? Solidarity { get; init; }
    public decimal? ChurchTax { get; init; }
    /// <summary>Erstattung positiv, Nachzahlung negativ.</summary>
    public decimal? Result { get; init; }
}

/// <param name="Own">Eigene Zahl bei der Abgabe; <c>null</c>, wenn es keine Schätzung gab.</param>
public sealed record NoticeRow(string Label, decimal? Own, decimal Notice, decimal? Difference);

/// <param name="Received">Tag, an dem der Bescheid als bekannt gegeben gilt.</param>
/// <param name="Until">Letzter Tag der Einspruchsfrist.</param>
public sealed record ObjectionPeriod(DateOnly Received, DateOnly Until, bool Passed);

/// <param name="Matches">Ob alles bis auf Rundungen übereinstimmt; <c>null</c>, wenn nichts zu vergleichen ist.</param>
public sealed record NoticeView(AssessmentNotice Notice, IReadOnlyList<NoticeRow> Rows, bool? Matches, ObjectionPeriod? Objection);

/// <summary>Vergleicht den Steuerbescheid mit der eigenen Rechnung. Reine Gegenüberstellung: Ob ein Einspruch sinnvoll ist, sagt die App nie.</summary>
public static class AssessmentNotices
{
    /// <summary>Bis hierhin gilt ein Unterschied als Rundung.</summary>
    private const decimal Rounding = 1m;

    /// <summary>
    /// Einspruchsfrist: ein Monat ab Bekanntgabe (§ 355 AO). Ein Brief gilt am vierten Tag nach der Aufgabe zur Post als bekannt gegeben, bis Ende 2024 am dritten
    /// (§ 122 Abs. 2 AO). Fällt ein Ende auf ein Wochenende, zählt der nächste Werktag (§ 108 Abs. 3 AO). Feiertage kennt die App nicht; die Frist ist dann länger, nie kürzer.
    /// </summary>
    public static (DateOnly Received, DateOnly Until) Objection(DateOnly issued)
    {
        var received = ReturnDeadlines.NextWorkday(issued.AddDays(issued.Year >= 2025 ? 4 : 3));
        return (received, ReturnDeadlines.NextWorkday(received.AddMonths(1)));
    }

    public static NoticeView Compare(AssessmentNotice notice, SubmittedFigures? own, DateOnly today)
    {
        var rows = new List<NoticeRow>();
        void Add(string label, decimal? value, decimal? mine)
        {
            if (value is { } v) rows.Add(new NoticeRow(label, mine, v, v - mine));
        }

        Add("Zu versteuerndes Einkommen", notice.TaxableIncome, own?.TaxableIncome);
        Add("Einkommensteuer", notice.IncomeTax, own?.IncomeTax);
        Add("Solidaritätszuschlag", notice.Solidarity, own?.Solidarity);
        Add("Kirchensteuer", notice.ChurchTax, own?.ChurchTax);
        Add(notice.Result < 0m ? "Nachzahlung" : "Erstattung", notice.Result, own?.Refund);
        var compared = rows.Where(r => r.Difference is not null).ToList();
        ObjectionPeriod? period = null;
        if (notice.IssuedOn is { } issued)
        {
            var (received, until) = Objection(issued);
            period = new ObjectionPeriod(received, until, today > until);
        }

        return new NoticeView(notice, rows, compared.Count == 0 ? null : compared.All(r => Math.Abs(r.Difference!.Value) <= Rounding), period);
    }
}
