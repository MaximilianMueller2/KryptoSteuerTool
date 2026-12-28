using System.Globalization;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Application.Equities;

/// <summary>Eine Pflichtmeldung. <paramref name="Items"/>: Punkte einer Ad-hoc-Meldung (8-K), 2.02 sind Geschäftszahlen.</summary>
public sealed record CompanyFiling(string Accession, string Form, DateOnly Filed, string Items, string Document);

/// <summary>Ein Kauf oder Verkauf am Markt durch Vorstand, Aufsicht oder Großaktionär. Ohne Namen, nur mit einer Kennung zum Zählen.</summary>
/// <param name="Planned">Lange vorher festgelegt (Regel 10b5-1), sagt also nichts über heute.</param>
/// <param name="Usd"><c>null</c>, wenn der Preis in der Meldung fehlt.</param>
public sealed record InsiderTrade(DateOnly Day, string Person, string Role, bool Buy, bool Planned, decimal? Usd);

/// <summary>Gespeicherte Ereignisse eines Unternehmens.</summary>
/// <param name="Results">Tage, an denen Geschäftszahlen kamen, ältester zuerst.</param>
/// <param name="Trades">Je ausgewerteter Meldung (Kennung) die Geschäfte darin.</param>
/// <param name="Skipped">So viele Meldungen im Zeitraum blieben ungelesen.</param>
public sealed record CompanyEvents(IReadOnlyList<DateOnly> Results, IReadOnlyDictionary<string, IReadOnlyList<InsiderTrade>> Trades, int Skipped);

/// <param name="From">Frühester und spätester Tag, so weit daneben wie früher höchstens.</param>
/// <param name="OffDays">So viele Tage lag dieselbe Schätzung früher höchstens daneben.</param>
/// <param name="Checked">An so vielen früheren Terminen geprüft.</param>
/// <param name="Moves">Kursbewegung in Prozent an den letzten Terminen, jüngster zuerst.</param>
/// <param name="UsualMove">Übliche Bewegung über dieselbe Zahl an Tagen, ohne Vorzeichen.</param>
public sealed record ResultDates(DateOnly Last, DateOnly? Next, DateOnly? From, DateOnly? Until, int OffDays, int Checked, IReadOnlyList<ResultMove> Moves, double? UsualMove);
public sealed record ResultMove(DateOnly Day, double Percent);

/// <param name="Unpriced">Geschäfte ohne Preis in der Meldung; ihre Summe fehlt.</param>
public sealed record InsiderSummary(int Days, int Buyers, decimal BoughtUsd, int Sellers, decimal SoldUsd, decimal PlannedSoldUsd, int Unpriced, int Skipped, IReadOnlyList<InsiderTrade> Buys);

/// <summary>Liest die Liste der Pflichtmeldungen (<c>/submissions/</c>) und Meldungen über eigene Geschäfte (Form 4). Reine Funktionen.</summary>
public static class CompanyFilings
{
    public const int InsiderDays = 180, MostForms = 60;
    private const int Year = 364, MostOff = 14, MostMoves = 8, Shown = 6;

    public static IReadOnlyList<CompanyFiling> Read(JsonElement root)
    {
        var recent = root.GetProperty("filings").GetProperty("recent");
        string[] Column(string name) => recent.TryGetProperty(name, out var c) ? [.. c.EnumerateArray().Select(e => e.GetString() ?? "")] : [];
        var (accession, form, filed, items, document) = (Column("accessionNumber"), Column("form"), Column("filingDate"), Column("items"), Column("primaryDocument"));
        return [.. accession.Select((a, i) => new CompanyFiling(a, form[i], DateOnly.ParseExact(filed[i], "yyyy-MM-dd", CultureInfo.InvariantCulture), items.ElementAtOrDefault(i) ?? "", document.ElementAtOrDefault(i) ?? "")).OrderBy(f => f.Filed)];
    }

    /// <summary>
    /// Tage mit Geschäftszahlen. Manche Unternehmen melden unter demselben Punkt auch Zwischenstände; deshalb zählt zu jedem Quartals- oder Jahresbericht die letzte Meldung in den 45 Tagen davor.
    /// </summary>
    public static IReadOnlyList<DateOnly> ResultsOf(IReadOnlyList<CompanyFiling> filings)
    {
        var news = filings.Where(f => f.Form == "8-K" && f.Items.Split(',').Contains("2.02")).Select(f => f.Filed).ToArray();
        var reports = filings.Where(f => f.Form is "10-Q" or "10-K").Select(f => f.Filed).ToArray();
        var known = reports.Select(r => news.LastOrDefault(n => n <= r && r.DayNumber - n.DayNumber <= 45)).Where(d => d != default).Distinct().ToList();
        // Die Zahlen kommen oft einige Tage vor dem ausführlichen Bericht.
        if (news.Length > 0 && known.Count > 0 && news[^1].DayNumber - known[^1].DayNumber > 60) known.Add(news[^1]);
        return known;
    }

    /// <summary>Der nächste Termin aus demselben Quartal des Vorjahres, 52 Wochen später. Wie gut das trifft, prüft die Rechnung an den früheren Terminen selbst.</summary>
    public static ResultDates? DatesOf(IReadOnlyList<DateOnly> results, IReadOnlyList<SeriesPoint> closes, DateOnly today)
    {
        if (results.Count == 0) return null;
        static int? Before(IReadOnlyList<DateOnly> all, int i) => Enumerable.Range(1, 5).Select(b => i - b).Where(j => j >= 0).Select(j => (int?)j).FirstOrDefault(j => Math.Abs(all[i].DayNumber - all[j!.Value].DayNumber - Year) <= 45);
        var off = Enumerable.Range(0, results.Count).Select(i => Before(results, i) is { } b ? Math.Abs(results[i].DayNumber - results[b].DayNumber - Year) : (int?)null).OfType<int>().TakeLast(8).ToArray();
        var worst = off.Length == 0 ? 0 : off.Max();
        DateOnly? next = off.Length >= 2 && worst <= MostOff ? results.Select(r => r.AddDays(Year)).Where(d => d.DayNumber - results[^1].DayNumber > 45 && d.AddDays(MostOff) >= today).Cast<DateOnly?>().FirstOrDefault() : null;
        if (next is { } n && Workday(n) is var day) next = day;

        var moves = results.Select(r => MoveAt(closes, r)).OfType<ResultMove>().TakeLast(MostMoves).Reverse().ToArray();
        var usual = closes.Select(c => MoveAt(closes, c.Day)).OfType<ResultMove>().Where(m => m.Day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !results.Contains(m.Day)).Select(m => Math.Abs(m.Percent)).Order().ToArray();
        return new(results[^1], next, next?.AddDays(-worst), next?.AddDays(worst), worst, off.Length, moves, usual.Length < 20 ? null : usual[usual.Length / 2]);
    }

    private static DateOnly Workday(DateOnly d) => d.DayOfWeek switch { DayOfWeek.Saturday => d.AddDays(-1), DayOfWeek.Sunday => d.AddDays(1), _ => d };

    /// <summary>Vom Schluss des Handelstags davor bis zum Schluss des Handelstags danach: Ob die Zahlen vor oder nach der Börse kamen, steht nicht sicher fest.</summary>
    private static ResultMove? MoveAt(IReadOnlyList<SeriesPoint> closes, DateOnly day)
    {
        var (from, to) = (Skip(day, -1), Skip(day, 1));
        var (before, after) = (closes.FirstOrDefault(c => c.Day == from), closes.FirstOrDefault(c => c.Day == to));
        return before is { Value: > 0 } && after is { Value: > 0 } ? new(day, (double)(after.Value / before.Value - 1) * 100) : null;

        static DateOnly Skip(DateOnly d, int step)
        {
            do d = d.AddDays(step); while (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday);
            return d;
        }
    }

    /// <summary>Meldungen über eigene Geschäfte im Zeitraum, jüngste zuerst.</summary>
    public static IReadOnlyList<CompanyFiling> FormsOf(IReadOnlyList<CompanyFiling> filings, DateOnly today) => [.. filings.Where(f => f.Form == "4" && f.Filed >= today.AddDays(-InsiderDays) && f.Document.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)).Reverse()];

    /// <summary>Liest eine Meldung „Form 4“. Es zählen nur Käufe (P) und Verkäufe (S) am Markt, keine Zuteilungen oder Optionen.</summary>
    /// <returns>Leer, wenn die Meldung ein anderes Unternehmen betrifft.</returns>
    public static IReadOnlyList<InsiderTrade> ReadForm(Stream xml, int cik)
    {
        using var reader = XmlReader.Create(xml, new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        var root = XDocument.Load(reader).Root!;
        if (!int.TryParse(root.Element("issuer")?.Element("issuerCik")?.Value, CultureInfo.InvariantCulture, out var issuer) || issuer != cik) return [];
        static bool Yes(XElement? e) => e?.Value.Trim() is "1" or "true";
        static decimal? Amount(XElement? e) => decimal.TryParse(e?.Element("value")?.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;
        var owner = root.Element("reportingOwner");
        var relation = owner?.Element("reportingOwnerRelationship");
        var title = relation?.Element("officerTitle")?.Value.Trim();
        var role = Yes(relation?.Element("isOfficer")) ? title is { Length: > 0 } ? title[..Math.Min(title.Length, 80)] : "Officer" : Yes(relation?.Element("isDirector")) ? "Director" : Yes(relation?.Element("isTenPercentOwner")) ? "10% Owner" : "";
        var person = owner?.Element("reportingOwnerId")?.Element("rptOwnerCik")?.Value ?? "";
        var planned = Yes(root.Element("aff10b5One"));
        return
        [
            .. (root.Element("nonDerivativeTable")?.Elements("nonDerivativeTransaction") ?? []).Where(t => t.Element("transactionCoding")?.Element("transactionCode")?.Value is "P" or "S").Select(t =>
            {
                var amounts = t.Element("transactionAmounts");
                var (shares, price) = (Amount(amounts?.Element("transactionShares")), Amount(amounts?.Element("transactionPricePerShare")));
                return new InsiderTrade(DateOnly.ParseExact(t.Element("transactionDate")!.Element("value")!.Value[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture), person, role,
                    t.Element("transactionCoding")!.Element("transactionCode")!.Value == "P", planned, price > 0 ? shares * price : null);
            }),
        ];
    }

    public static InsiderSummary InsiderOf(CompanyEvents events, DateOnly today)
    {
        var trades = events.Trades.Values.SelectMany(t => t).Where(t => t.Day >= today.AddDays(-InsiderDays)).ToArray();
        // Lange geplante Käufe sagen nichts über heute.
        var buys = trades.Where(t => t is { Buy: true, Planned: false }).OrderByDescending(t => t.Day).ToArray();
        var sales = trades.Where(t => !t.Buy).ToArray();
        return new(InsiderDays, buys.Select(t => t.Person).Distinct().Count(), buys.Sum(t => t.Usd ?? 0), sales.Select(t => t.Person).Distinct().Count(), sales.Sum(t => t.Usd ?? 0),
            sales.Where(t => t.Planned).Sum(t => t.Usd ?? 0), buys.Concat(sales).Count(t => t.Usd is null), events.Skipped, [.. buys.Take(Shown)]);
    }
}
