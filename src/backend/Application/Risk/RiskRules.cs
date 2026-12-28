using System.Globalization;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Application.Risk;

/// <summary>Ein Warnzeichen mit fester Grenze.</summary>
/// <param name="Value">Wert je Monat aus damals Bekanntem.</param>
/// <param name="Margin">So nah an der Grenze steht es „kurz davor“.</param>
internal sealed record RiskRule(string Id, string Area, string Name, Func<RiskMonths, double?[]> Value, double Limit, bool Above, double Margin, Func<double, string> Format, string On, string Off, string Why)
{
    public bool Hits(double value) => Above ? value > Limit : value < Limit;
    public bool Near(double value) => !Hits(value) && Math.Abs(value - Limit) <= Margin;
}

/// <summary>Alle Warnzeichen des Barometers. Grenzen sind die gebräuchlichen; geschaut wird nie auf Werte, die damals noch nicht veröffentlicht waren.</summary>
internal static class RiskRules
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    /// <summary>Nur diese vier bestimmen die Zahl.</summary>
    public static readonly RiskRule[] Counted =
    [
        new("curve", "state", "Yield Curve", m => m.Rolling(m.Minus(m.Of(RiskIds.Yield10), m.Of(RiskIds.Bill)), 12, w => w.Min()), 0, false, 0.25, Points,
            "In den letzten zwölf Monaten brachten kurze Staatsanleihen mehr Zinsen als lange.", "Lange Staatsanleihen brachten das ganze Jahr mehr Zinsen als kurze. Das ist der Normalfall.",
            "Kurze Zinsen über langen heißen: Die Notenbank bremst, und der Markt erwartet schwächere Zeiten. Gezeigt ist der kleinste Abstand der letzten zwölf Monate zwischen zehn Jahren und drei Monaten."),
        new("trend", "investors", "10-Month MA", m => m.Ratio(m.Shares, m.Rolling(m.Shares, 10, w => w.Average())), 0, false, 0.02, Percent,
            "US-Aktien stehen unter dem Durchschnitt der letzten zehn Monate.", "US-Aktien stehen über dem Durchschnitt der letzten zehn Monate.",
            "Große Abstürze begannen selten aus einem steigenden Markt heraus. Meist drehte der Trend vorher, und der größte Teil des Verlusts kam danach."),
        new("permits", "economy", "Building Permits", m => m.Change(m.Of(RiskIds.Permits, 1), 12), -0.1, false, 0.03, Percent,
            "In den USA werden mindestens 10 % weniger Wohnungen genehmigt als vor einem Jahr.", "Die Zahl der genehmigten Wohnungen in den USA ist nicht eingebrochen.",
            "Wohnungen werden mit Kredit gebaut. Brechen die Genehmigungen ein, leidet die Wirtschaft oft einige Monate später."),
        new("oil", "world", "Oil Price", m => m.Change(m.Of(RiskIds.Oil, 1), 12), 0.5, true, 0.1, Percent, "Öl kostet mindestens die Hälfte mehr als vor einem Jahr.", "Öl hat sich in einem Jahr nicht sprunghaft verteuert.",
            "Ein Sprung des Ölpreises, oft durch Krieg oder Sperrung eines Seewegs, belastet fast jedes Unternehmen."),
    ];

    /// <summary>Zur Einordnung, jeweils mit eigener Bilanz; sie ändern die Zahl nicht.</summary>
    public static readonly RiskRule[] Others =
    [
        new("sahm", "economy", "Sahm Rule", m => m.Of(RiskIds.Sahm, 1), 0.5, true, 0.1, Points, "Die Arbeitslosigkeit steigt so schnell wie sonst nur zu Beginn einer Rezession.", "Die Arbeitslosigkeit steigt nicht auffällig.",
            "Vergleicht die Arbeitslosenquote der letzten drei Monate mit dem tiefsten Stand des Jahres davor."),
        new("inflation", "economy", "Inflation (CPI)", m => m.Change(m.Of(RiskIds.Prices, 1), 12), 0.04, true, 0.005, Percent, "Die Preise in den USA steigen schnell.", "Die Preise in den USA steigen nicht außergewöhnlich schnell.",
            "Hohe Inflation zwingt die Notenbank zu hohen Zinsen. Das drückt die Kurse und nimmt ihr Spielraum, in einer Krise zu helfen."),
        new("spread", "stress", "Credit Spread", m => m.Difference(m.Minus(m.Of(RiskIds.Corporate), m.Of(RiskIds.Yield10)), 6), 0.5, true, 0.1, Points, "Unternehmen müssen deutlich höhere Aufschläge auf ihre Schulden zahlen als vor einem halben Jahr.",
            "Die Zinsaufschläge für Unternehmen sind nicht gesprungen.", "Verlangen Geldgeber plötzlich mehr, rechnen sie mit Ausfällen. Gezeigt ist die Veränderung des Aufschlags in sechs Monaten."),
        new("premium", "stress", "Excess Bond Premium", m => m.Of(RiskIds.BondPremium, 1), 0.5, true, 0.1, Points, "Geldgeber verlangen mehr Aufschlag, als die Zahlen der Unternehmen erklären. Sie sind nervös.",
            "Geldgeber sind nicht auffällig nervös.", "Die US-Notenbank rechnet aus den Zinsen der Unternehmen heraus, was sich mit deren Lage erklären lässt. Der Rest ist Angst. Frühere Werte werden nachträglich neu berechnet."),
        new("lending", "banks", "Bank Lending Standards", m => m.Of(RiskIds.Lending, 1, 6), 20, true, 5, v => v.ToString("+0;−0;0", German) + " %", "Viele US-Banken vergeben strenger Kredite.", "Die US-Banken vergeben Kredite nicht auffällig strenger.",
            "Anteil der Banken, die strenger wurden, minus Anteil der lockereren. Wird Kredit knapp, geraten schwache Unternehmen in Not."),
        new("conditions", "stress", "Financial Conditions (NFCI)", m => m.Of(RiskIds.Conditions), 0, true, 0.1, Points, "Geld und Kredit sind knapper als im langjährigen Mittel.", "Geld und Kredit sind leichter zu haben als im langjährigen Mittel.",
            "Fasst über hundert Werte aus Geld-, Anleihe- und Aktienmarkt zusammen. Frühere Werte werden nachträglich geändert, deshalb sieht die Bilanz besser aus, als sie damals war."),
        new("valuation", "valuation", "Buffett Indicator", m => m.Rank(m.Ratio(m.Of(RiskIds.Equities, 5, 6), m.Of(RiskIds.Output, 4, 6))), 0.8, true, 0.05, Place,
            "US-Aktien sind im Vergleich zur Wirtschaftsleistung teurer als in den meisten Jahren zuvor.", "US-Aktien sind im Vergleich zur Wirtschaftsleistung nicht außergewöhnlich teuer.",
            "Hohe Bewertungen können Jahre anhalten und sagen nichts darüber, wann es fällt. Sie lassen aber mehr Raum nach unten. 100 % heißt: so teuer wie nie zuvor."),
        new("runup", "investors", "3-Year Return", m => m.Change(m.Shares, 36), 0.5, true, 0.05, Percent, "US-Aktien sind in drei Jahren um mehr als die Hälfte gestiegen.", "US-Aktien sind in drei Jahren nicht außergewöhnlich stark gestiegen.",
            "Studien fanden nach steilen Anstiegen einzelner Branchen mehr Abstürze. Für den ganzen Markt bestätigt sich das hier nicht."),
        new("threats", "world", "Geopolitical Threats", m => m.Of(RiskIds.Threats), 150, true, 20, v => v.ToString("0", German), "Zeitungen schreiben ungewöhnlich viel über drohende Kriege.",
            "Drohende Kriege sind kein außergewöhnlich großes Thema.", "Zählt seit 1900 Artikel über Kriegsdrohungen, Aufmarsch, Atomwaffen und Terrorgefahr. 100 ist der Durchschnitt. Kriege und Drohungen allein ließen die Kurse früher selten abstürzen."),
        new("policy", "world", "Economic Policy Uncertainty", m => m.Mean(RiskIds.Policy), 200, true, 25, v => v.ToString("0", German), "Zeitungen in den USA schreiben sehr viel über unsichere Wirtschaftspolitik.",
            "Unsichere Wirtschaftspolitik ist kein auffällig großes Thema.", "Zählt Artikel über Zölle, Haushalt, Steuern und Notenbank. 100 ist der Durchschnitt der Jahre 1985 bis 2009."),
        new("gap", "credit", "Credit-to-GDP Gap", m => m.Gap, 2, true, 1, v => v.ToString("+0.0;−0.0;0", German), "Die Schulden von Haushalten und Unternehmen wachsen deutlich schneller als die Wirtschaft.", "Die privaten Schulden liegen nicht über ihrem langfristigen Trend.",
            "Abstand der privaten Schulden zu ihrem Trend, in Prozentpunkten der Wirtschaftsleistung. Für die Bank für Internationalen Zahlungsausgleich das wichtigste langfristige Zeichen für Bankenkrisen; ab 10 gilt es dort als kritisch. So hoch stand es in den USA nur vor 2008."),
        new("service", "credit", "Debt Service Ratio", m => m.Service, 1, true, 0.3, v => v.ToString("+0.0;−0.0;0", German), "Zins und Tilgung verschlingen einen deutlich größeren Teil des Einkommens als üblich.", "Zins und Tilgung belasten Haushalte und Unternehmen nicht stärker als üblich.",
            "Anteil des Einkommens für Zins und Tilgung, verglichen mit dem Schnitt von 15 Jahren, in Prozentpunkten. Die App nähert ihn mit der Formel der Bank für Internationalen Zahlungsausgleich aus Schulden und Marktzinsen."),
        new("credit", "credit", "Credit Growth", m => m.Difference(m.Debt, 36), 8, true, 1, v => v.ToString("+0.0;−0.0;0", German), "Die privaten Schulden sind in drei Jahren stark gestiegen, gemessen an der Wirtschaftsleistung.", "Die privaten Schulden wachsen nicht auffällig.",
            "Veränderung der privaten Schulden in drei Jahren, in Prozentpunkten der Wirtschaftsleistung. Vielen Finanzkrisen ging ein Kreditboom voraus."),
        new("corporate", "credit", "Corporate Debt / GDP", m => m.Difference(m.Share(RiskIds.CompanyDebt), 36), 3, true, 0.5, v => v.ToString("+0.0;−0.0;0", German), "Die Unternehmen haben sich in drei Jahren stark verschuldet.", "Die Unternehmen verschulden sich nicht auffällig.",
            "Veränderung der Unternehmensschulden in drei Jahren, in Prozentpunkten der Wirtschaftsleistung."),
        new("defaults", "credit", "Loan Delinquencies", m => m.Difference(m.Of(RiskIds.Defaults, 5, 6), 12), 0.3, true, 0.1, Points, "Unternehmen geraten bei ihren Bankkrediten in Verzug, mehr als vor einem Jahr.", "Unternehmen bedienen ihre Bankkredite nicht schlechter als vor einem Jahr.",
            "Veränderung des Anteils der Firmenkredite, die mindestens 30 Tage im Verzug sind, in Prozentpunkten."),
        new("houses", "credit", "Real House Prices", m => m.Change(m.Of(RiskIds.Houses, 5, 6), 12), 0, false, 0.01, Percent, "Häuser in den USA werden nach Abzug der Inflation billiger.", "Häuser in den USA verlieren nach Abzug der Inflation nicht an Wert.",
            "Fallende Hauspreise entwerten die Sicherheiten der Banken. Vor 2008 war das der Auslöser."),
        new("cape", "valuation", "CAPE", m => m.Rank(m.Earnings.Cape), 0.8, true, 0.05, Place, "US-Aktien sind gemessen an den Gewinnen von zehn Jahren teurer als meist zuvor.", "US-Aktien sind gemessen an den Gewinnen von zehn Jahren nicht außergewöhnlich teuer.",
            "Börsenwert geteilt durch den Schnitt der Gewinne aus zehn Jahren, ohne Inflation. 100 % heißt: so teuer wie nie zuvor. Wann es fällt, sagt das nicht."),
        new("bonus", "valuation", "Equity Risk Premium", m => m.Rank(m.Earnings.Premium), 0.2, false, 0.05, Place, "Aktien versprechen kaum mehr als sichere Staatsanleihen.", "Aktien versprechen den üblichen Aufschlag gegenüber Staatsanleihen.",
            "Was Aktien nach ihren Gewinnen mehr bringen sollten als Staatsanleihen. Ist der Aufschlag klein, lohnt das Risiko wenig."),
        new("divergence", "valuation", "Prices vs. Earnings", m => m.Zip(m.Change(m.Shares, 12), m.Change(m.Of(Assets.FactorIds.Profits, 5, 6), 12), (p, e) => p > 0.1 && e < 0 ? p - e : Math.Min(p - e, 0.1)), 0.1, true, 0, Percent, "Die Kurse steigen stark, obwohl die Gewinne sinken.", "Kurse und Gewinne laufen nicht auseinander.",
            "Schlägt an, wenn US-Aktien in einem Jahr um mehr als 10 % steigen und die Gewinne aller US-Unternehmen zugleich fallen."),
        new("vix", "stress", "VIX", m => m.Mean(RiskIds.Vix), 25, true, 3, v => v.ToString("0.0", German), "Anleger erwarten starke Schwankungen der Aktien.", "Anleger erwarten keine starken Schwankungen der Aktien.", "Erwartete Schwankung der US-Aktien aus Preisen von Optionen, Schnitt des Monats. Der VIX springt meist erst, wenn die Kurse schon fallen."),
        new("bonds", "stress", "Treasury Volatility", m => m.Rank(m.BondSwings), 0.8, true, 0.05, Place, "Die Zinsen von US-Staatsanleihen schwanken ungewöhnlich stark.", "Die Zinsen von US-Staatsanleihen schwanken nicht ungewöhnlich stark.",
            "Tatsächliche Schwankung der zehnjährigen Zinsen über 20 Handelstage. Ersatz für den MOVE Index, der erwartete Schwankungen misst und nicht frei verfügbar ist."),
        new("systemic", "stress", "CISS (USA)", m => m.Rank(m.Mean(RiskIds.Stress), 120), 0.8, true, 0.05, Place, "Mehrere Teile des US-Finanzsystems stehen gleichzeitig unter Druck.", "Das US-Finanzsystem steht nicht auffällig unter Druck.",
            "Stressindex der Europäischen Zentralbank. Er steigt vor allem, wenn Aktien, Anleihen, Geldmarkt, Banken und Währungen zugleich schwanken."),
        new("funding", "banks", "Funding Spread", m => m.Minus(m.Of(RiskIds.Paper), m.Of(RiskIds.Bill)), 0.4, true, 0.1, Points, "Banken zahlen für kurze Kredite deutlich mehr als der Staat.", "Banken leihen sich kurzfristig fast so günstig Geld wie der Staat.",
            "Zins kurzer Papiere von Finanzunternehmen minus Zins kurzer Staatspapiere. Der Abstand steigt, wenn Banken einander misstrauen. Er steht hier auch für Spannungen am Repo-Markt."),
        new("deposits", "banks", "Bank Deposits", m => m.Change(m.Of(RiskIds.Deposits, 1), 12), 0, false, 0.01, Percent, "Kunden ziehen Geld von US-Banken ab.", "Die Einlagen bei US-Banken schrumpfen nicht.", "Veränderung der Einlagen in einem Jahr. Flucht aus Einlagen brachte 2023 mehrere US-Banken zu Fall."),
        new("losses", "banks", "Loan Losses", m => m.Difference(m.Of(RiskIds.Losses, 5, 6), 12), 0.2, true, 0.05, Points, "Banken schreiben mehr Firmenkredite ab als vor einem Jahr.", "Banken schreiben nicht mehr Firmenkredite ab als vor einem Jahr.",
            "Veränderung des Anteils abgeschriebener Firmenkredite, in Prozentpunkten."),
        new("eurobanks", "banks", "Bank Stress (Euro)", m => m.Rank(m.Mean(RiskIds.EuroBanks), 120), 0.8, true, 0.05, Place, "Banken im Euroraum stehen unter Druck.", "Banken im Euroraum stehen nicht auffällig unter Druck.",
            "Anteil der Banken und Versicherer am Stressindex der Europäischen Zentralbank. Ersatz für Preise der Kreditausfallversicherungen (CDS), die nicht frei verfügbar sind."),
        new("yields", "state", "10Y Treasury Yield", m => m.Difference(m.Of(RiskIds.Yield10), 12), 1, true, 0.2, Points, "Lange Zinsen sind in einem Jahr um mehr als einen Punkt gestiegen.", "Lange Zinsen sind in einem Jahr nicht sprunghaft gestiegen.",
            "Veränderung des Zinses zehnjähriger US-Staatsanleihen in einem Jahr. Steigt er schnell, werden Kredite teurer und Aktien weniger attraktiv."),
        new("debt", "state", "US Debt / GDP", m => m.Difference(m.Of(RiskIds.PublicDebt, 5, 6), 36), 8, true, 2, v => v.ToString("+0.0;−0.0;0", German), "Die US-Staatsschulden sind in drei Jahren sprunghaft gestiegen.", "Die US-Staatsschulden sind in drei Jahren nicht sprunghaft gestiegen.",
            "Veränderung der Staatsschulden in drei Jahren, in Prozentpunkten der Wirtschaftsleistung. Sie steigen meist erst nach einem Absturz; als Vorzeichen half das nicht."),
        new("term", "state", "Term Premium", m => m.Difference(m.Of(RiskIds.TermPremium), 12), 0.5, true, 0.1, Points, "Anleger verlangen für lange Staatsanleihen deutlich mehr Aufschlag als vor einem Jahr.", "Der Aufschlag für lange Staatsanleihen ist nicht gesprungen.",
            "Mehr Zins dafür, dass man sein Geld lange bindet. Ein Sprung zeigt Zweifel an den Staatsfinanzen oder Angst vor Inflation."),
        new("auctions", "state", "Bid-to-Cover (10Y)", m => m.Rolling(m.Of(m.Averages(RiskIds.Auctions), 0, 2), 3, w => w.Average()), 2.4, false, 0.05, v => v.ToString("0.00", German), "Bei Auktionen von US-Staatsanleihen ist die Nachfrage schwach.", "Bei Auktionen von US-Staatsanleihen ist die Nachfrage normal.", "Gebote geteilt durch die angebotene Menge zehnjähriger Anleihen, Schnitt von drei Monaten."),
        new("italy", "state", "BTP–Bund Spread", m => m.Minus(m.Of(RiskIds.Italy, 1), m.Of(RiskIds.Germany, 1)), 2, true, 0.3, Points, "Italien zahlt deutlich mehr Zinsen als Deutschland. Der Euroraum steht unter Spannung.", "Italien zahlt nicht auffällig mehr Zinsen als Deutschland.",
            "Abstand der zehnjährigen Zinsen in Prozentpunkten. Er sprang in der Eurokrise 2011, US-Aktien stürzten damals aber nicht ab."),
        new("industry", "economy", "Industrial Production", m => m.Change(m.Of(RiskIds.Industry, 1), 12), 0, false, 0.005, Percent, "Die US-Industrie stellt weniger her als vor einem Jahr.", "Die US-Industrie schrumpft nicht.", "Veränderung der Produktion in einem Jahr."),
        new("orders", "economy", "Philly Fed Survey", m => m.Rolling(m.Of(RiskIds.Factories), 3, w => w.Average()), -5, false, 5, v => v.ToString("+0.0;−0.0;0", German), "Mehr Industriefirmen melden schlechtere als bessere Geschäfte.", "Die Industriefirmen melden keine schlechteren Geschäfte.",
            "Umfrage der Notenbank von Philadelphia seit 1968, Schnitt von drei Monaten. Ersatz für den ISM-Einkaufsmanagerindex, der nicht frei verfügbar ist."),
        new("sentiment", "economy", "Consumer Sentiment", m => m.Change(m.Of(RiskIds.Confidence, 1), 12), -0.1, false, 0.03, Percent, "Die Stimmung der Verbraucher in den USA ist eingebrochen.", "Die Stimmung der Verbraucher in den USA ist nicht eingebrochen.",
            "Veränderung des Konsumentenvertrauens der Universität Michigan in einem Jahr. Wer sich sorgt, kauft weniger."),
        new("margin", "investors", "Margin Debt", m => m.Rank(m.Share(RiskIds.Margin)), 0.8, true, 0.05, Place, "Anleger haben ungewöhnlich viel Geld geliehen, um Aktien zu kaufen.", "Anleger kaufen Aktien nicht ungewöhnlich stark auf Kredit.",
            "Kredite der Broker an ihre Kunden, gemessen an der Wirtschaftsleistung. Fallen die Kurse, müssen Anleger mit Kredit verkaufen und verstärken den Fall."),
        new("positions", "investors", "COT Index (S&P 500)", m => m.Crowding, 90, true, 5, v => v.ToString("0", German), "Große Spekulanten setzen so stark auf steigende US-Aktien wie selten in drei Jahren.", "Große Spekulanten setzen nicht außergewöhnlich stark auf steigende US-Aktien.",
            "0 heißt: so vorsichtig wie nie in den letzten drei Jahren, 100: so zuversichtlich wie nie. Extreme gelten als Warnung vor einer Wende."),
    ];

    public static IEnumerable<RiskRule> All => Counted.Concat(Others);

    private static string Percent(double value) => (value * 100).ToString("+0.#;−0.#;0", German) + " %";
    private static string Points(double value) => value.ToString("+0.00;−0.00;0", German);
    private static string Place(double value) => "Rang " + value.ToString("P0", German).Replace(' ', ' ');
}
