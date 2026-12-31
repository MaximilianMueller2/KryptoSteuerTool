using ClosedXML.Excel;
using KryptoSteuer.Application.Reports;

namespace KryptoSteuer.Reports;

/// <summary>
/// Excel-Bericht: ein Blatt je Abschnitt; Beträge als Zahlen mit deutschem Format (zwei Nachkommastellen), Summen als Werte der gerundeten Zeilen.
/// Gesamtbericht mit Blatt „Konten“ (Beitrag je Konto); Kontonachweis nur mit den Buchungen eines Kontos.
/// </summary>
public static class XlsxReportRenderer
{
    private const string EurFormat = "#,##0.00";
    private const string QtyFormat = "#,##0.##########";

    public static byte[] Render(TaxReportData data)
    {
        using var wb = new XLWorkbook();
        Cover(wb.AddWorksheet("Deckblatt"), data);
        Summary(wb.AddWorksheet("Zusammenfassung"), data);
        Directory(wb.AddWorksheet("Kontenverzeichnis"), data);
        if (data.Scope is null) Accounts(wb.AddWorksheet("Konten"), data);
        Disposals(wb.AddWorksheet("Veräußerungen"), data);
        Incomes(wb.AddWorksheet("Laufende Einkünfte"), data);
        FuturesMonths(wb.AddWorksheet("Futures je Monat"), data);
        FuturesRecords(wb.AddWorksheet("Futures"), data);
        Transfers(wb.AddWorksheet("Transfers"), data);
        Movements(wb.AddWorksheet("Bestandsentwicklung"), data);
        if (data.OpeningRows.Count > 0) Openings(wb.AddWorksheet("Anfangsbestände"), data);
        Holdings(wb.AddWorksheet("Bestand 31.12."), data);
        if (data.SpecialRows.Count > 0) Special(wb.AddWorksheet("Besondere Vorgänge"), data);
        if (data.ReportedRows.Count > 0) Reported(wb.AddWorksheet("Abgleich Meldungen"), data);
        NonCrypto(wb.AddWorksheet("Nicht-Krypto"), data);
        if (data.Scope is null) Prices(wb.AddWorksheet("Kurse"), data);
        Audit(wb.AddWorksheet("Korrekturen"), data);
        Sources(wb.AddWorksheet("Quellen"), data);
        Procedure(wb.AddWorksheet("Verfahren"), data);

        using var stream = new MemoryStream();
        wb.SaveAs(stream);
        return stream.ToArray();
    }

    private static void Header(IXLWorksheet ws, int row, params string[] titles)
    {
        for (var i = 0; i < titles.Length; i++) ws.Cell(row, i + 1).Value = titles[i];
        var range = ws.Range(row, 1, row, titles.Length);
        range.Style.Font.Bold = true;
        range.Style.Fill.BackgroundColor = XLColor.LightGray;
    }

    private static void Eur(IXLCell cell, decimal value)
    {
        cell.Value = value;
        cell.Style.NumberFormat.Format = EurFormat;
    }

    private static void Qty(IXLCell cell, decimal value)
    {
        cell.Value = value;
        cell.Style.NumberFormat.Format = QtyFormat;
    }

    private static void Date(IXLCell cell, DateOnly value)
    {
        cell.Value = value.ToDateTime(TimeOnly.MinValue);
        cell.Style.DateFormat.Format = "dd.MM.yyyy";
    }

    private static void Pair(IXLWorksheet ws, ref int row, string label, string value)
    {
        ws.Cell(row, 1).Value = label;
        ws.Cell(row, 1).Style.Font.Bold = true;
        ws.Cell(row, 2).Value = value;
        row++;
    }

    private static void Cover(IXLWorksheet ws, TaxReportData d)
    {
        var c = d.Cover;
        var row = 1;
        ws.Cell(row++, 1).Value = ReportFormat.Title(d);
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 16;
        row++;
        Pair(ws, ref row, "Name", c.TaxpayerName ?? "(nicht angegeben)");
        if (d.Scope is { } s)
        {
            Pair(ws, ref row, "Konto", ReportFormat.ScopeLabel(s));
            Pair(ws, ref row, "Kennung", s.Identifier ?? "(nicht angegeben)");
        }
        Pair(ws, ref row, "Steuerjahr", c.Year.ToString(ReportFormat.De));
        Pair(ws, ref row, "Erstellt am", ReportFormat.Stamp(c.CreatedAtUtc));
        Pair(ws, ref row, "Regelsatz", c.RuleSet + (c.Reform2027 ? " + Reform-Entwurf 2027 (nicht beschlossen)" : string.Empty));
        Pair(ws, ref row, "Verbrauchsfolge", c.Method == "Fifo" ? "FIFO je Konto" : c.Method);
        Pair(ws, ref row, "Kursquellen", c.PriceSources.Count == 0 ? "–" : string.Join("; ", c.PriceSources));
        Pair(ws, ref row, "Status", ReportFormat.Status(c.IsDraft, c.OpenFindings));
        Pair(ws, ref row, "Hash der Eingabedaten", c.InputHash);
        row++;
        if (d.Scope is not null) ws.Cell(row++, 1).Value = ReportFormat.ScopeNote;
        ws.Cell(row++, 1).Value = ReportFormat.FeeNote;
        ws.Cell(row, 1).Value = ReportFormat.Disclaimer;
        ws.Column(1).Width = 28;
        ws.Column(2).Width = 80;
    }

    private static void Summary(IXLWorksheet ws, TaxReportData d)
    {
        var row = 1;
        void Section(string title) { ws.Cell(row, 1).Value = title; ws.Cell(row, 1).Style.Font.Bold = true; row++; }
        void Line(string label, decimal value) { ws.Cell(row, 1).Value = label; Eur(ws.Cell(row, 2), value); row++; }
        void Note(string text) { ws.Cell(row, 1).Value = text; ws.Cell(row, 1).Style.Font.Italic = true; row += 2; }
        static decimal Rd(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
        var scoped = d.Scope is not null;

        if (scoped) Note(ReportFormat.ScopeNote);

        Section(scoped
            ? "Beitrag zu Anlage SO – private Veräußerungsgeschäfte (§ 23 EStG), steuerpflichtige Veräußerungen dieses Kontos"
            : "Anlage SO – private Veräußerungsgeschäfte (andere Wirtschaftsgüter, § 23 EStG), nur steuerpflichtige Veräußerungen");
        Line("Veräußerungspreis (EUR)", d.So23.ProceedsEur);
        Line("Anschaffungskosten (EUR)", d.So23.CostEur);
        Line("davon Kaufgebühren (EUR)", d.So23.AcquisitionFeesEur);
        Line("Werbungskosten / Verkaufsgebühren (EUR)", d.So23.FeesEur);
        Line("Gewinn/Verlust (EUR)", d.So23.GainEur);
        if (!scoped)
        {
            Line("Andere private Veräußerungsgeschäfte (eigene Angabe, EUR)", d.So23.OtherPrivateSalesEur);
            Line("Verlustvortrag aus dem Vorjahr (eigene Angabe, EUR)", d.So23.LossCarryInEur);
            Line("Davon verrechnet (EUR)", d.So23.LossUsedEur);
            Line("Verbleibender Verlustvortrag (EUR)", d.So23.LossCarryOutEur);
            Line($"Steuerpflichtig nach Freigrenze und Verlustvortrag ({ReportFormat.Eur(d.So23.FreigrenzeEur)} EUR Freigrenze)", d.So23.TaxableEur);
            Note(ReportFormat.FreigrenzeHinweis23);
        }
        else row++;
        Note(ReportFormat.FeeNote);

        Section(scoped ? "Beitrag zu Anlage SO – Einkünfte aus sonstigen Leistungen (§ 22 Nr. 3 EStG)" : "Anlage SO – Einkünfte aus sonstigen Leistungen (§ 22 Nr. 3 EStG)");
        Line("Einnahmen (EUR)", d.So22.IncomeEur);
        if (!scoped)
        {
            Line("Werbungskosten (EUR)", d.So22.ExpensesEur);
            Line("Ergebnis (EUR)", d.So22.NetEur);
            Line($"Steuerpflichtig nach Freigrenze ({ReportFormat.Eur(d.So22.FreigrenzeEur)} EUR Freigrenze)", d.So22.TaxableEur);
            Note(ReportFormat.FreigrenzeHinweis22);
        }
        else row++;

        Section(scoped ? "Beitrag zu Anlage KAP – Termingeschäfte (Futures)" : "Anlage KAP – Termingeschäfte (Futures)");
        Line("Realisierte Gewinne (EUR)", Rd(d.Futures.RealizedGainsEur));
        Line("Realisierte Verluste (EUR)", Rd(d.Futures.RealizedLossesEur));
        Line("Funding-Gebühren netto (EUR)", Rd(d.Futures.FundingNetEur));
        Line("Handelsgebühren (EUR)", Rd(d.Futures.TradingFeesEur));
        Line("Liquidationen (EUR)", Rd(d.Futures.LiquidationEur));
        Line("Ergebnis (EUR)", Rd(d.Futures.NetEur));
        Note(ReportFormat.KapHinweis);

        if (!scoped)
        {
            Section("Wertpapiere");
            Note(ReportFormat.WertpapiereHinweis);
        }

        if (d.OpenFindings.Count > 0)
        {
            Section("Offene Befunde (Ergebnis ist ein Entwurf)");
            foreach (var f in d.OpenFindings) { ws.Cell(row++, 1).Value = f; }
        }

        if (d.HintLines.Count > 0)
        {
            Section("Hinweise zu den Daten");
            foreach (var h in d.HintLines) { ws.Cell(row++, 1).Value = h; }
        }

        ws.Column(1).Width = 110;
        ws.Column(2).Width = 18;
    }

    private static void Accounts(IXLWorksheet ws, TaxReportData d)
    {
        Header(ws, 1, "Konto", "Plattform", "Verkäufe", "Veräußerungspreis EUR", "Anschaffungskosten EUR", "davon Kaufgebühren EUR", "Verkaufsgebühren EUR",
            "Gewinn steuerpflichtig EUR", "Gewinn steuerfrei (Haltefrist) EUR", "Staking und Co. EUR", "Futures EUR");
        var row = 2;
        foreach (var a in d.AccountRows)
        {
            ws.Cell(row, 1).Value = a.Account;
            ws.Cell(row, 2).Value = a.Platform;
            ws.Cell(row, 3).Value = a.Disposals;
            Eur(ws.Cell(row, 4), a.ProceedsEur);
            Eur(ws.Cell(row, 5), a.CostEur);
            Eur(ws.Cell(row, 6), a.AcquisitionFeesEur);
            Eur(ws.Cell(row, 7), a.SaleFeesEur);
            Eur(ws.Cell(row, 8), a.TaxableGainEur);
            Eur(ws.Cell(row, 9), a.TaxFreeGainEur);
            Eur(ws.Cell(row, 10), a.IncomeEur);
            Eur(ws.Cell(row, 11), a.FuturesNetEur);
            row++;
        }

        ws.Cell(row, 1).Value = "Summe";
        ws.Cell(row, 1).Style.Font.Bold = true;
        ws.Cell(row, 3).Value = d.AccountRows.Sum(a => a.Disposals);
        Eur(ws.Cell(row, 4), d.AccountRows.Sum(a => a.ProceedsEur));
        Eur(ws.Cell(row, 5), d.AccountRows.Sum(a => a.CostEur));
        Eur(ws.Cell(row, 6), d.AccountRows.Sum(a => a.AcquisitionFeesEur));
        Eur(ws.Cell(row, 7), d.AccountRows.Sum(a => a.SaleFeesEur));
        Eur(ws.Cell(row, 8), d.AccountRows.Sum(a => a.TaxableGainEur));
        Eur(ws.Cell(row, 9), d.AccountRows.Sum(a => a.TaxFreeGainEur));
        Eur(ws.Cell(row, 10), d.AccountRows.Sum(a => a.IncomeEur));
        Eur(ws.Cell(row, 11), d.AccountRows.Sum(a => a.FuturesNetEur));
        ws.Columns().AdjustToContents();
    }

    private static void Disposals(IXLWorksheet ws, TaxReportData d)
    {
        Header(ws, 1, "Asset", "Konto", "Menge", "Angeschafft", "Veräußert", "Haltetage", "Anschaffungskosten EUR", "davon Kaufgebühren EUR", "Erlös EUR",
            "Verkaufsgebühren EUR", "Gewinn/Verlust EUR", "Steuerpflichtig", "Behandlung", "Kursquelle", "Transaktions-ID", "Anschaffung (ID)");
        var row = 2;
        foreach (var r in d.Disposals.Rows)
        {
            ws.Cell(row, 1).Value = r.Asset;
            ws.Cell(row, 2).Value = r.Account;
            Qty(ws.Cell(row, 3), r.Quantity);
            Date(ws.Cell(row, 4), r.Acquired);
            Date(ws.Cell(row, 5), r.Disposed);
            ws.Cell(row, 6).Value = r.HoldingDays;
            Eur(ws.Cell(row, 7), r.CostEur);
            Eur(ws.Cell(row, 8), r.AcquisitionFeeEur);
            Eur(ws.Cell(row, 9), r.ProceedsEur);
            Eur(ws.Cell(row, 10), r.FeeEur);
            Eur(ws.Cell(row, 11), r.GainEur);
            ws.Cell(row, 12).Value = ReportFormat.YesNo(r.Taxable);
            ws.Cell(row, 13).Value = r.Treatment;
            ws.Cell(row, 14).Value = r.PriceSource;
            ws.Cell(row, 15).Value = r.TransactionId;
            ws.Cell(row, 16).Value = r.AcquisitionId;
            row++;
        }

        row++;
        void Total(string label, decimal v) { ws.Cell(row, 1).Value = label; ws.Cell(row, 1).Style.Font.Bold = true; Eur(ws.Cell(row, 11), v); row++; }
        Total("Summe steuerpflichtig (Gewinne)", d.Disposals.TaxableGainEur);
        Total("Summe steuerpflichtig (Verluste)", d.Disposals.TaxableLossEur);
        Total("Summe steuerpflichtig (Netto)", d.Disposals.TaxableNetEur);
        Total("Summe steuerfrei nach Frist (Netto)", d.Disposals.TaxFreeNetEur);
        ws.SheetView.FreezeRows(1);
        ws.Columns().AdjustToContents();
    }

    private static void Incomes(IXLWorksheet ws, TaxReportData d)
    {
        Header(ws, 1, "Datum", "Asset", "Konto", "Menge", "Wert EUR", "Art", "Zählt als Einkunft", "Kursquelle", "Transaktions-ID");
        var row = 2;
        foreach (var i in d.Incomes)
        {
            Date(ws.Cell(row, 1), i.Date);
            ws.Cell(row, 2).Value = i.Asset;
            ws.Cell(row, 3).Value = i.Account;
            Qty(ws.Cell(row, 4), i.Quantity);
            Eur(ws.Cell(row, 5), i.ValueEur);
            ws.Cell(row, 6).Value = i.Kind;
            ws.Cell(row, 7).Value = ReportFormat.YesNo(i.CountsAsIncome);
            ws.Cell(row, 8).Value = i.PriceSource;
            ws.Cell(row, 9).Value = i.TransactionId;
            row++;
        }

        row++;
        ws.Cell(row, 1).Value = "Summe Einkünfte";
        ws.Cell(row, 1).Style.Font.Bold = true;
        Eur(ws.Cell(row, 5), d.So22.IncomeEur);
        ws.SheetView.FreezeRows(1);
        ws.Columns().AdjustToContents();
    }

    private static void FuturesMonths(IXLWorksheet ws, TaxReportData d)
    {
        Header(ws, 1, "Konto", "Monat", "Buchungen", "Realisiert EUR", "Funding EUR", "Gebühren EUR", "Liquidationen EUR", "Ergebnis EUR");
        var row = 2;
        foreach (var m in d.FuturesMonthRows)
        {
            ws.Cell(row, 1).Value = m.Account;
            ws.Cell(row, 2).Value = m.Month;
            ws.Cell(row, 3).Value = m.Records;
            Eur(ws.Cell(row, 4), m.RealizedEur);
            Eur(ws.Cell(row, 5), m.FundingEur);
            Eur(ws.Cell(row, 6), m.FeesEur);
            Eur(ws.Cell(row, 7), m.LiquidationEur);
            Eur(ws.Cell(row, 8), m.NetEur);
            row++;
        }

        if (d.FuturesMonthRows.Count == 0) ws.Cell(2, 1).Value = "Keine Futures in diesem Jahr.";
        ws.SheetView.FreezeRows(1);
        ws.Columns().AdjustToContents();
    }

    private static void FuturesRecords(IXLWorksheet ws, TaxReportData d)
    {
        Header(ws, 1, "Zeitpunkt (UTC)", "Konto", "Asset", "Art", "Betrag (Asset)", "Betrag EUR", "Gebühr EUR", "Kursquelle", "Transaktions-ID");
        var row = 2;
        foreach (var f in d.FuturesRecordRows)
        {
            ws.Cell(row, 1).Value = f.TimestampUtc.UtcDateTime;
            ws.Cell(row, 1).Style.DateFormat.Format = "dd.MM.yyyy HH:mm:ss";
            ws.Cell(row, 2).Value = f.Account;
            ws.Cell(row, 3).Value = f.Asset;
            ws.Cell(row, 4).Value = f.Kind;
            Qty(ws.Cell(row, 5), f.Amount);
            Eur(ws.Cell(row, 6), f.AmountEur);
            Eur(ws.Cell(row, 7), f.FeeEur);
            ws.Cell(row, 8).Value = f.PriceSource;
            ws.Cell(row, 9).Value = f.TransactionId;
            row++;
        }

        if (d.FuturesRecordRows.Count == 0) ws.Cell(2, 1).Value = "Keine Futures in diesem Jahr.";
        ws.SheetView.FreezeRows(1);
        ws.Columns().AdjustToContents();
    }

    private static void Holdings(IXLWorksheet ws, TaxReportData d)
    {
        Header(ws, 1, "Konto", "Asset", "Angeschafft", "Restmenge", "Restkosten EUR", "Regime", "Steuerfrei ab");
        var row = 2;
        foreach (var h in d.Holdings)
        {
            ws.Cell(row, 1).Value = h.Account;
            ws.Cell(row, 2).Value = h.Asset;
            Date(ws.Cell(row, 3), h.Acquired);
            Qty(ws.Cell(row, 4), h.Quantity);
            Eur(ws.Cell(row, 5), h.CostEur);
            ws.Cell(row, 6).Value = h.Regime;
            Date(ws.Cell(row, 7), h.TaxFreeFrom);
            row++;
        }

        ws.SheetView.FreezeRows(1);
        ws.Columns().AdjustToContents();
    }

    private static void Audit(IXLWorksheet ws, TaxReportData d)
    {
        Header(ws, 1, "Zeitpunkt (UTC)", "Objekt", "Begründung", "Stand danach");
        var row = 2;
        foreach (var a in d.Audit)
        {
            ws.Cell(row, 1).Value = ReportFormat.Stamp(a.AtUtc);
            ws.Cell(row, 2).Value = a.Entity;
            ws.Cell(row, 3).Value = a.Reason;
            ws.Cell(row, 4).Value = a.After ?? "(entfernt)";
            row++;
        }

        if (d.Audit.Count == 0)
            ws.Cell(2, 1).Value = d.Scope is null ? "Keine manuellen Korrekturen." : "Korrekturen und Entscheidungen stehen im Gesamtreport.";
        ws.Columns().AdjustToContents();
    }

    private static void Directory(IXLWorksheet ws, TaxReportData d)
    {
        Header(ws, 1, "Konto", "Plattform", "Land", "Art", "Kennung", "Daten von", "Daten bis", "Buchungen im Jahr", "Datenquellen");
        var row = 2;
        foreach (var a in d.DirectoryRows)
        {
            ws.Cell(row, 1).Value = a.Account;
            ws.Cell(row, 2).Value = a.Platform;
            ws.Cell(row, 3).Value = a.Country ?? "–";
            ws.Cell(row, 4).Value = a.Type;
            ws.Cell(row, 5).Value = a.Identifier ?? "(nicht angegeben)";
            if (a.DataFrom is { } from) Date(ws.Cell(row, 6), from);
            if (a.DataTo is { } to) Date(ws.Cell(row, 7), to);
            ws.Cell(row, 8).Value = a.TransactionsInYear;
            ws.Cell(row, 9).Value = a.Sources;
            row++;
        }

        ws.Columns().AdjustToContents();
    }

    private static void Transfers(IXLWorksheet ws, TaxReportData d)
    {
        Header(ws, 1, "Datum (Europe/Berlin)", "Asset", "Von", "Nach", "Gesendet", "Angekommen", "Netzwerkgebühr", "Zuordnung", "Auszahlung (ID)", "Eingang (ID)");
        var row = 2;
        foreach (var t in d.TransferRows)
        {
            ws.Cell(row, 1).Value = ReportFormat.Berlin(t.AtUtc);
            ws.Cell(row, 2).Value = t.Asset;
            ws.Cell(row, 3).Value = t.From;
            ws.Cell(row, 4).Value = t.To;
            Qty(ws.Cell(row, 5), t.Sent);
            Qty(ws.Cell(row, 6), t.Received);
            Qty(ws.Cell(row, 7), t.NetworkFee);
            ws.Cell(row, 8).Value = t.Matching;
            ws.Cell(row, 9).Value = t.OutId;
            ws.Cell(row, 10).Value = t.InId;
            row++;
        }

        if (d.TransferRows.Count == 0) ws.Cell(2, 1).Value = "Keine Transfers zwischen eigenen Konten in diesem Jahr.";
        ws.SheetView.FreezeRows(1);
        ws.Columns().AdjustToContents();
    }

    private static void NonCrypto(IXLWorksheet ws, TaxReportData d)
    {
        Header(ws, 1, "Konto", "Bereich", "Buchungen", "Euro-Eingänge", "Euro-Ausgänge");
        var row = 2;
        foreach (var r in d.NonCryptoRows)
        {
            ws.Cell(row, 1).Value = r.Account;
            ws.Cell(row, 2).Value = r.Category;
            ws.Cell(row, 3).Value = r.Count;
            Eur(ws.Cell(row, 4), r.EurInEur);
            Eur(ws.Cell(row, 5), r.EurOutEur);
            row++;
        }

        if (d.NonCryptoRows.Count == 0) ws.Cell(2, 1).Value = "Keine Buchungen ohne Krypto-Bezug in diesem Jahr.";
        ws.SheetView.FreezeRows(1);
        ws.Columns().AdjustToContents();
    }

    private static void Special(IXLWorksheet ws, TaxReportData d)
    {
        Header(ws, 1, "Datum", "Konto", "Vorgang", "Coins", "Behandlung", "Vermerk der Quelle", "Transaktion");
        var row = 2;
        foreach (var s in d.SpecialRows)
        {
            Date(ws.Cell(row, 1), s.Date);
            string[] texts = [s.Account, s.Label, s.Assets, s.Treatment, s.Note ?? "", s.TransactionId];
            for (var i = 0; i < texts.Length; i++) ws.Cell(row, i + 2).Value = texts[i];
            row++;
        }

        ws.SheetView.FreezeRows(1);
        ws.Columns().AdjustToContents();
        ws.Cell(row + 1, 1).Value = ReportFormat.SpecialNote;
    }

    private static void Reported(IXLWorksheet ws, TaxReportData d)
    {
        Header(ws, 1, "Konto", "Coin", "Gruppe", "Buchungen", "Menge", "Summe EUR");
        var row = 2;
        foreach (var r in d.ReportedRows)
        {
            ws.Cell(row, 1).Value = r.Account;
            ws.Cell(row, 2).Value = r.Asset;
            ws.Cell(row, 3).Value = r.Label;
            ws.Cell(row, 4).Value = r.Count;
            Qty(ws.Cell(row, 5), r.Quantity);
            if (r.ValueEur is { } value) Eur(ws.Cell(row, 6), value);
            else ws.Cell(row, 6).Value = ReportFormat.EurOrUnknown(null);
            row++;
        }

        ws.SheetView.FreezeRows(1);
        ws.Columns().AdjustToContents();
        ws.Cell(row + 1, 1).Value = ReportFormat.ReportedNote;
    }

    private static void Movements(IXLWorksheet ws, TaxReportData d)
    {
        Header(ws, 1, "Konto", "Asset", "Anfang 01.01.", "Käufe/Tausch +", "Zuflüsse +", "Einzahlungen +", "Verkäufe/Tausch −", "Auszahlungen −", "Gebühren −",
            "Futures ±", "Ende 31.12.", "Bestand laut Berechnung", "Hinweis");
        var row = 2;
        foreach (var m in d.MovementRows)
        {
            ws.Cell(row, 1).Value = m.Account;
            ws.Cell(row, 2).Value = m.Asset;
            Qty(ws.Cell(row, 3), m.Opening);
            Qty(ws.Cell(row, 4), m.Bought);
            Qty(ws.Cell(row, 5), m.Inflows);
            Qty(ws.Cell(row, 6), m.Deposits);
            Qty(ws.Cell(row, 7), m.Sold);
            Qty(ws.Cell(row, 8), m.Withdrawals);
            Qty(ws.Cell(row, 9), m.Fees);
            Qty(ws.Cell(row, 10), m.Futures);
            Qty(ws.Cell(row, 11), m.Closing);
            Qty(ws.Cell(row, 12), m.CalculatedQuantity);
            ws.Cell(row, 13).Value = m.Note ?? "";
            row++;
        }

        ws.SheetView.FreezeRows(1);
        ws.Columns().AdjustToContents();
    }

    private static void Openings(IXLWorksheet ws, TaxReportData d)
    {
        Header(ws, 1, "Konto", "Asset", "Menge", "Erster Nachweis", "Angesetztes Kaufdatum", "Kosten EUR", "Grundlage");
        var row = 2;
        foreach (var o in d.OpeningRows)
        {
            ws.Cell(row, 1).Value = o.Account;
            ws.Cell(row, 2).Value = o.Asset;
            Qty(ws.Cell(row, 3), o.Quantity);
            Date(ws.Cell(row, 4), o.HeldOn);
            Date(ws.Cell(row, 5), o.Acquired);
            Eur(ws.Cell(row, 6), o.CostEur);
            ws.Cell(row, 7).Value = o.Basis;
            row++;
        }

        ws.Cell(row + 1, 1).Value = ReportFormat.OpeningNote;
        ws.SheetView.FreezeRows(1);
        ws.Columns(1, 7).AdjustToContents(1, row);
    }

    private static void Prices(IXLWorksheet ws, TaxReportData d)
    {
        Header(ws, 1, "Asset", "Kursdatum (UTC)", "EUR je Einheit", "Quelle", "Verwendungen", "Erste Verwendung", "Letzte Verwendung");
        var row = 2;
        foreach (var p in d.PriceRows)
        {
            ws.Cell(row, 1).Value = p.Asset;
            ws.Cell(row, 2).Value = p.QuotedAtUtc is { } q ? ReportFormat.Stamp(q) : "–";
            ws.Cell(row, 3).Value = p.EurPrice;
            ws.Cell(row, 3).Style.NumberFormat.Format = "#,##0.00##########";
            ws.Cell(row, 4).Value = p.Source;
            ws.Cell(row, 5).Value = p.Uses;
            ws.Cell(row, 6).Value = ReportFormat.Berlin(p.FirstUseUtc);
            ws.Cell(row, 7).Value = ReportFormat.Berlin(p.LastUseUtc);
            row++;
        }

        if (d.PriceRows.Count == 0) ws.Cell(2, 1).Value = "Alle Buchungen des Jahres lauten auf EUR; es wurden keine Kurse benötigt.";
        ws.SheetView.FreezeRows(1);
        ws.Columns().AdjustToContents();
    }

    private static void Procedure(IXLWorksheet ws, TaxReportData d)
    {
        var row = 1;
        ws.Cell(row, 1).Value = "Verfahrensdokumentation – so wurde gerechnet";
        ws.Cell(row, 1).Style.Font.Bold = true;
        ws.Cell(row, 1).Style.Font.FontSize = 14;
        row += 2;
        foreach (var section in d.ProcedureSections)
        {
            ws.Cell(row, 1).Value = section.Title;
            ws.Cell(row, 1).Style.Font.Bold = true;
            row++;
            foreach (var paragraph in section.Paragraphs)
            {
                ws.Cell(row, 1).Value = paragraph;
                ws.Cell(row, 1).Style.Alignment.WrapText = true;
                row++;
            }

            row++;
        }

        ws.Column(1).Width = 140;
    }

    private static void Sources(IXLWorksheet ws, TaxReportData d)
    {
        Header(ws, 1, "Quelle", "Datei", "SHA-256", "Festgeschrieben", "Zeitraum von", "Zeitraum bis");
        var row = 2;
        foreach (var s in d.Sources)
        {
            ws.Cell(row, 1).Value = s.Source;
            ws.Cell(row, 2).Value = s.FileName;
            ws.Cell(row, 3).Value = s.FileHash;
            ws.Cell(row, 4).Value = s.CommittedAtUtc is { } c ? ReportFormat.Stamp(c) : "–";
            ws.Cell(row, 5).Value = s.From is { } f ? ReportFormat.Berlin(f) : "–";
            ws.Cell(row, 6).Value = s.To is { } t ? ReportFormat.Berlin(t) : "–";
            row++;
        }

        ws.Columns().AdjustToContents();
    }
}
