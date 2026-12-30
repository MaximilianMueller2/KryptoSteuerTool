using System.Globalization;
using KryptoSteuer.Application.Reports;

namespace KryptoSteuer.Reports;

/// <summary>Deutsches Zahlen- und Datumsformat für alle Berichte.</summary>
internal static class ReportFormat
{
    public static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");

    public static string Eur(decimal v) => v.ToString("N2", De);

    public static string Qty(decimal v) => v.ToString("#,##0.##########", De);

    public static string Date(DateOnly d) => d.ToString("dd.MM.yyyy", De);

    public static string Stamp(DateTimeOffset t) => t.ToString("dd.MM.yyyy HH:mm 'UTC'", De);

    public static string Berlin(DateTimeOffset t) => KryptoSteuer.TaxEngine.Time.BerlinTime.DateOf(t).ToString("dd.MM.yyyy", De);

    public static string YesNo(bool v) => v ? "ja" : "nein";

    public static string Status(bool draft, int findings) =>
        draft ? $"ENTWURF: {findings} offene Befunde, Ergebnis noch nicht belastbar" : "final (keine offenen Befunde)";

    public const string FreigrenzeHinweis23 =
        "Freigrenze: Beträgt der Gesamtgewinn aus privaten Veräußerungsgeschäften im Jahr weniger als der Freigrenzenbetrag, bleibt er steuerfrei; " +
        "wird er erreicht oder überschritten, ist der gesamte Gewinn steuerpflichtig.";

    public const string FreigrenzeHinweis22 =
        "Freigrenze: Betragen die Einkünfte aus sonstigen Leistungen im Jahr weniger als der Freigrenzenbetrag, sind sie steuerfrei; " +
        "bei Erreichen oder Überschreiten ist der gesamte Betrag steuerpflichtig.";

    public const string KapHinweis =
        "Futures/Termingeschäfte (z. B. bei Bitget) gehören nicht zu § 23, sondern gelten als Einkünfte aus Kapitalvermögen (Anlage KAP, ausländischer Anbieter ohne inländischen Steuerabzug). " +
        "Die frühere Verlustverrechnungsgrenze von 20.000 EUR für Termingeschäfte ist durch das Jahressteuergesetz 2024 rückwirkend ab 2024 entfallen; für Jahre bis 2023 galt sie noch. " +
        "Funding- und Handelsgebühren sind in der Summe berücksichtigt. Die steuerliche Einordnung von Krypto-Futures bitte mit dem Steuerberater oder Finanzamt klären.";

    public const string WertpapiereHinweis =
        "Wertpapiere (z. B. Trade Republic): Die Jahressteuerbescheinigung des Brokers ist maßgeblich. Eine Anlage KAP ist nur nötig, wenn Erträge dort nicht oder " +
        "unvollständig versteuert wurden (z. B. Günstigerprüfung, Verlustbescheinigung). Dieser Bericht enthält nur Krypto; Wertpapiere stehen in einer eigenen Aufstellung.";

    /// <summary>Titel: Gesamtbericht oder Nachweis eines Kontos.</summary>
    public static string Title(TaxReportData d) =>
        d.Scope is null ? $"Steuerreport {d.Cover.Year}" : $"Kontonachweis {d.Cover.Year} – {d.Scope.Name}";

    public static string ScopeLabel(ReportScope s) =>
        $"{s.Name} ({s.Platform}{(string.IsNullOrWhiteSpace(s.Country) ? string.Empty : ", " + s.Country)}, {TypeLabel(s.Type)})";

    private static string TypeLabel(string type) => type switch
    {
        "Exchange" => "Börse",
        "Broker" => "Broker",
        "Wallet" => "Wallet",
        _ => type,
    };

    public const string ScopeNote =
        "Dieser Nachweis enthält nur die Buchungen dieses Kontos. Freigrenzen, Verlustvortrag und das steuerpflichtige Ergebnis gelten für die Summe " +
        "aller Konten und stehen im Gesamtreport; Korrekturen und Entscheidungen sind dort protokolliert.";

    public const string FeeNote =
        "Gebühren mindern den Gewinn: Kaufgebühren sind in den Anschaffungskosten enthalten (Spalte „davon Kaufgebühren“), Verkaufsgebühren werden vom Erlös abgezogen.";

    public const string DirectoryNote =
        "Alle Konten (Börsen, Broker, Wallets), deren Buchungen in die Berechnung eingehen. Die Kennung (Kunden-ID, Depotnummer oder Wallet-Adresse) ordnet " +
        "das Konto dem Steuerpflichtigen zu; der Zeitraum nennt die erste und letzte erfasste Buchung bis zum Jahresende.";

    public const string TransferNote =
        "Transfers zwischen eigenen Konten sind keine Veräußerung; Anschaffungsdatum und -kosten gehen auf das Zielkonto über. " +
        "Die IDs entsprechen den Transaktions-IDs der Plattformen in den Rohdaten.";

    public const string NonCryptoNote =
        "Diese Buchungen sind importiert und gespeichert, fließen aber nicht in die Krypto-Berechnung ein: Wertpapiere, Dividenden und Zinsen " +
        "gehören in die Anlage KAP (maßgeblich ist die Jahressteuerbescheinigung des Brokers), Euro-Ein- und Auszahlungen sind reine Geldbewegungen. " +
        "Beträge sind die Summen der Euro-Beine.";

    public const string MovementNote =
        "Mengen je Konto und Coin aus den Buchungen: Anfang + Käufe/Tausch + Zuflüsse + Einzahlungen − Verkäufe/Tausch − Auszahlungen − Gebühren ± Futures = Ende. " +
        "Der Endbestand lässt sich mit dem Kontoauszug der Plattform zum 31.12. abgleichen. „Bestand laut Berechnung“ ist die Restmenge der Anschaffungen (FIFO).";

    public const string ReportedNote =
        "Ab 2026 melden Börsen und Broker diese Jahressummen je Coin an das Bundeszentralamt für Steuern (KStTG). Die Tabelle zeigt dieselben Gruppen, gerechnet aus den eigenen Buchungen: " +
        "„Gekauft“ und „Verkauft“ gegen Euro oder eine andere Währung mit dem Handelsbetrag, alles andere mit dem Marktwert, jeweils ohne Gebühren. Kleine Unterschiede sind üblich, weil Anbieter andere Kurse nutzen oder Gebühren und Stablecoins anders zählen. " +
        "„unbekannt“ heißt: Für mindestens eine Buchung fehlt der Kurs. Futures und eigene Wallets gehören nicht dazu. Der Abgleich ändert nichts an der Berechnung.";

    public const string SpecialNote =
        "Airdrops, Hard Forks, DeFi, Umstellungen und Wrapping, erkannt an Buchungsart und Vermerk der Quelle, mit der angewendeten Behandlung. Staking und Lending stehen unter „Laufende Einkünfte“.";

    public static string EurOrUnknown(decimal? v) => v is { } x ? Eur(x) : "unbekannt";

    public const string OpeningNote =
        "Diese Coins waren nachweislich da, ihr Kauf steht aber nicht in den Daten: Sie lagen schon vor der ersten Buchung auf dem Konto oder kamen später ohne Buchung dazu (siehe Grundlage). " +
        "„Erster Nachweis“ ist die erste Buchung, die sie belegt. " +
        "Ist das Kaufdatum unbekannt, beginnt die Haltefrist erst dort. Geschätzte Werte sind als Schätzung gekennzeichnet.";

    public const string PriceNote =
        "Alle EUR-Kurse, die für Tausch, Zuflüsse und Futures verwendet wurden. Tageskurse der EZB gelten höchstens 5 Tage (Wochenenden, Feiertage), Kurse der Börsen höchstens 1 Stunde. " +
        "Buchungen, die direkt auf EUR lauten, brauchen keinen Kurs.";

    public const string Disclaimer = "Berechnungshilfe, keine Steuerberatung. Bitte die Werte vor der Abgabe prüfen.";
}
