using KryptoSteuer.Application.Reports;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace KryptoSteuer.Reports;

/// <summary>PDF-Bericht (QuestPDF, A4 quer): Deckblatt, Zusammenfassung zum Eintragen, Einzelaufstellung, laufende Einkünfte, Bestand, Korrekturen, Quellen.</summary>
public static class PdfReportRenderer
{
    static PdfReportRenderer()
    {
        // QuestPDF Community-Lizenz: kostenlos für Privatpersonen und kleine Unternehmen.
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public static byte[] Render(TaxReportData d)
    {
        var c = d.Cover;
        var scoped = d.Scope is not null;
        static string Rd(decimal v) => ReportFormat.Eur(Math.Round(v, 2, MidpointRounding.AwayFromZero)) + " EUR";
        return Document.Create(doc =>
        {
            doc.Page(page =>
            {
                Setup(page, d);
                page.Content().Column(col =>
                {
                    col.Spacing(6);
                    col.Item().Text(ReportFormat.Title(d)).FontSize(24).Bold();
                    col.Item().Text(c.TaxpayerName ?? "(Name nicht angegeben)").FontSize(14);
                    var meta = new List<(string, string)>();
                    if (d.Scope is { } s)
                    {
                        meta.Add(("Konto", ReportFormat.ScopeLabel(s)));
                        meta.Add(("Kennung", s.Identifier ?? "(nicht angegeben)"));
                    }
                    meta.AddRange([
                        ("Steuerjahr", c.Year.ToString(ReportFormat.De)),
                        ("Erstellt am", ReportFormat.Stamp(c.CreatedAtUtc)),
                        ("Regelsatz", c.RuleSet + (c.Reform2027 ? " + Reform-Entwurf 2027 (nicht beschlossen)" : string.Empty)),
                        ("Verbrauchsfolge", c.Method == "Fifo" ? "FIFO je Konto" : c.Method),
                        ("Kursquellen", c.PriceSources.Count == 0 ? "–" : string.Join("; ", c.PriceSources)),
                        ("Status", ReportFormat.Status(c.IsDraft, c.OpenFindings)),
                        ("Hash der Eingabedaten", c.InputHash),
                    ]);
                    col.Item().PaddingTop(10).Element(e => KeyValues(e, meta));
                    if (scoped) col.Item().PaddingTop(10).Text(ReportFormat.ScopeNote).Italic();
                    col.Item().PaddingTop(4).Text(ReportFormat.FeeNote).Italic();
                    col.Item().PaddingTop(10).Text("Inhalt").Bold();
                    col.Item().Text(string.Join(" · ", Contents(d))).FontSize(8);
                    if (d.OpenFindings.Count > 0)
                    {
                        col.Item().PaddingTop(10).Text(scoped ? "Offene Befunde dieses Kontos" : "Offene Befunde").Bold();
                        foreach (var f in d.OpenFindings.Take(30)) col.Item().Text("• " + f).FontSize(8);
                        if (d.OpenFindings.Count > 30) col.Item().Text($"… und {d.OpenFindings.Count - 30} weitere (siehe App, Schritt „Prüfen“).").FontSize(8);
                    }

                    if (d.HintLines.Count > 0)
                    {
                        col.Item().PaddingTop(10).Text("Hinweise zu den Daten").Bold();
                        foreach (var h in d.HintLines) col.Item().Text("• " + h).FontSize(8);
                    }
                });
            });

            doc.Page(page =>
            {
                Setup(page, d);
                page.Content().Column(col =>
                {
                    col.Spacing(4);
                    col.Item().Text(scoped ? "Beitrag dieses Kontos" : "Zusammenfassung zum Eintragen").FontSize(16).Bold();

                    Heading(col, scoped
                        ? "Anlage SO – private Veräußerungsgeschäfte (§ 23 EStG), steuerpflichtige Veräußerungen dieses Kontos"
                        : "Anlage SO – private Veräußerungsgeschäfte (andere Wirtschaftsgüter, § 23 EStG), nur steuerpflichtige Veräußerungen");
                    var so23 = new List<(string, string)>
                    {
                        ("Veräußerungspreis", ReportFormat.Eur(d.So23.ProceedsEur) + " EUR"),
                        ("Anschaffungskosten", ReportFormat.Eur(d.So23.CostEur) + " EUR"),
                        ("  davon Kaufgebühren", ReportFormat.Eur(d.So23.AcquisitionFeesEur) + " EUR"),
                        ("Werbungskosten (Verkaufsgebühren)", ReportFormat.Eur(d.So23.FeesEur) + " EUR"),
                        ("Gewinn/Verlust", ReportFormat.Eur(d.So23.GainEur) + " EUR"),
                    };
                    if (!scoped)
                        so23.AddRange([
                            ("Andere private Veräußerungsgeschäfte (eigene Angabe)", ReportFormat.Eur(d.So23.OtherPrivateSalesEur) + " EUR"),
                            ("Verlustvortrag aus dem Vorjahr (eigene Angabe)", ReportFormat.Eur(d.So23.LossCarryInEur) + " EUR"),
                            ("Davon verrechnet / verbleibend", ReportFormat.Eur(d.So23.LossUsedEur) + " EUR / " + ReportFormat.Eur(d.So23.LossCarryOutEur) + " EUR"),
                            ($"Steuerpflichtig (Freigrenze {ReportFormat.Eur(d.So23.FreigrenzeEur)} EUR, nach Verlustvortrag)", ReportFormat.Eur(d.So23.TaxableEur) + " EUR"),
                        ]);
                    col.Item().Element(e => KeyValues(e, so23));
                    col.Item().Text(scoped ? ReportFormat.ScopeNote : ReportFormat.FreigrenzeHinweis23).FontSize(8).Italic();

                    Heading(col, "Anlage SO – Einkünfte aus sonstigen Leistungen (§ 22 Nr. 3 EStG)");
                    var so22 = new List<(string, string)> { ("Einnahmen", ReportFormat.Eur(d.So22.IncomeEur) + " EUR") };
                    if (!scoped)
                        so22.AddRange([
                            ("Werbungskosten", ReportFormat.Eur(d.So22.ExpensesEur) + " EUR"),
                            ("Ergebnis", ReportFormat.Eur(d.So22.NetEur) + " EUR"),
                            ($"Steuerpflichtig (Freigrenze {ReportFormat.Eur(d.So22.FreigrenzeEur)} EUR)", ReportFormat.Eur(d.So22.TaxableEur) + " EUR"),
                        ]);
                    col.Item().Element(e => KeyValues(e, so22));
                    if (!scoped) col.Item().Text(ReportFormat.FreigrenzeHinweis22).FontSize(8).Italic();

                    Heading(col, "Anlage KAP – Termingeschäfte (Futures)");
                    var f = d.Futures;
                    col.Item().Element(e => KeyValues(e, [
                        ("Realisierte Gewinne", Rd(f.RealizedGainsEur)), ("Realisierte Verluste", Rd(f.RealizedLossesEur)),
                        ("Funding-Gebühren netto", Rd(f.FundingNetEur)), ("Handelsgebühren", Rd(f.TradingFeesEur)),
                        ("Liquidationen", Rd(f.LiquidationEur)), ("Ergebnis", Rd(f.NetEur)),
                    ]));
                    col.Item().Text(ReportFormat.KapHinweis).FontSize(8).Italic();

                    if (!scoped)
                    {
                        Heading(col, "Wertpapiere");
                        col.Item().Text(ReportFormat.WertpapiereHinweis).FontSize(8).Italic();
                    }
                });
            });

            doc.Page(page =>
            {
                Setup(page, d);
                page.Content().Column(col =>
                {
                    col.Spacing(4);
                    col.Item().Text("Kontenverzeichnis").FontSize(16).Bold();
                    col.Item().Text(ReportFormat.DirectoryNote).FontSize(8).Italic();
                    if (d.DirectoryRows.Count == 0) col.Item().Text("Keine Buchungen.");
                    else
                        col.Item().PaddingTop(4).Element(e => Table(e,
                            ["Konto", "Plattform", "Land", "Art", "Kennung", "Daten von", "Daten bis", "Buchungen im Jahr", "Datenquellen"],
                            [1.4f, 1.1f, 0.5f, 0.7f, 2.2f, 0.9f, 0.9f, 0.9f, 1.6f],
                            d.DirectoryRows.Select(a => new[]
                            {
                                a.Account, a.Platform, a.Country ?? "–", a.Type, a.Identifier ?? "(nicht angegeben)",
                                a.DataFrom is { } f ? ReportFormat.Date(f) : "–", a.DataTo is { } t ? ReportFormat.Date(t) : "–",
                                a.TransactionsInYear.ToString(ReportFormat.De), a.Sources,
                            }).ToList(), rightAligned: [7]));
                });
            });

            if (!scoped && d.AccountRows.Count > 0)
            {
                doc.Page(page =>
                {
                    Setup(page, d);
                    page.Content().Column(col =>
                    {
                        col.Spacing(4);
                        col.Item().Text("Aufschlüsselung je Konto").FontSize(16).Bold();
                        col.Item().Text("So setzt sich das Ergebnis aus den einzelnen Börsen, Brokern und Wallets zusammen. Für jedes Konto gibt es einen eigenen Kontonachweis.")
                            .FontSize(8).Italic();
                        var rows = d.AccountRows.Select(a => new[]
                        {
                            a.Account, a.Platform, a.Disposals.ToString(ReportFormat.De), ReportFormat.Eur(a.ProceedsEur), ReportFormat.Eur(a.CostEur),
                            ReportFormat.Eur(a.AcquisitionFeesEur), ReportFormat.Eur(a.SaleFeesEur), ReportFormat.Eur(a.TaxableGainEur), ReportFormat.Eur(a.TaxFreeGainEur),
                            ReportFormat.Eur(a.IncomeEur), ReportFormat.Eur(a.FuturesNetEur),
                        }).ToList();
                        rows.Add([
                            "Summe", "", d.AccountRows.Sum(a => a.Disposals).ToString(ReportFormat.De), ReportFormat.Eur(d.AccountRows.Sum(a => a.ProceedsEur)),
                            ReportFormat.Eur(d.AccountRows.Sum(a => a.CostEur)), ReportFormat.Eur(d.AccountRows.Sum(a => a.AcquisitionFeesEur)),
                            ReportFormat.Eur(d.AccountRows.Sum(a => a.SaleFeesEur)), ReportFormat.Eur(d.AccountRows.Sum(a => a.TaxableGainEur)),
                            ReportFormat.Eur(d.AccountRows.Sum(a => a.TaxFreeGainEur)), ReportFormat.Eur(d.AccountRows.Sum(a => a.IncomeEur)),
                            ReportFormat.Eur(d.AccountRows.Sum(a => a.FuturesNetEur)),
                        ]);
                        col.Item().PaddingTop(4).Element(e => Table(e,
                            ["Konto", "Plattform", "Verkäufe", "Erlös EUR", "Kosten EUR", "davon Kaufgeb. EUR", "Verkaufsgeb. EUR", "Gewinn stpfl. EUR", "Gewinn steuerfrei EUR", "Staking u. Co. EUR", "Futures EUR"],
                            [1.6f, 1.2f, 0.8f, 1.1f, 1.1f, 1.1f, 1.1f, 1.1f, 1.1f, 1.1f, 1.1f], rows, rightAligned: [2, 3, 4, 5, 6, 7, 8, 9, 10]));
                    });
                });
            }

            doc.Page(page =>
            {
                Setup(page, d);
                page.Content().Column(col =>
                {
                    col.Item().Text("Einzelaufstellung aller Veräußerungen").FontSize(16).Bold();
                    if (d.Disposals.Rows.Count == 0) col.Item().Text("Keine Veräußerungen in diesem Jahr.");
                    else
                        col.Item().PaddingTop(4).Element(e => Table(e,
                            ["Asset", "Konto", "Menge", "Angeschafft", "Veräußert", "Tage", "Kosten EUR", "davon Kaufgeb.", "Erlös EUR", "Verkaufsgeb.", "Gewinn EUR", "Pflichtig", "Kursquelle", "Verkauf (ID)", "Anschaffung (ID)"],
                            [0.7f, 1.1f, 1.1f, 0.9f, 0.9f, 0.5f, 0.9f, 0.8f, 0.9f, 0.8f, 0.9f, 0.6f, 0.8f, 1.6f, 1.6f],
                            d.Disposals.Rows.Select(r => new[]
                            {
                                r.Asset, r.Account, ReportFormat.Qty(r.Quantity), ReportFormat.Date(r.Acquired), ReportFormat.Date(r.Disposed), r.HoldingDays.ToString(ReportFormat.De),
                                ReportFormat.Eur(r.CostEur), ReportFormat.Eur(r.AcquisitionFeeEur), ReportFormat.Eur(r.ProceedsEur), ReportFormat.Eur(r.FeeEur),
                                ReportFormat.Eur(r.GainEur), ReportFormat.YesNo(r.Taxable), r.PriceSource, r.TransactionId, r.AcquisitionId,
                            }).ToList(),
                            rightAligned: [2, 5, 6, 7, 8, 9, 10]));
                    col.Item().PaddingTop(6).Element(e => KeyValues(e, [
                        ("Summe steuerpflichtig (Gewinne)", ReportFormat.Eur(d.Disposals.TaxableGainEur) + " EUR"),
                        ("Summe steuerpflichtig (Verluste)", ReportFormat.Eur(d.Disposals.TaxableLossEur) + " EUR"),
                        ("Summe steuerpflichtig (Netto)", ReportFormat.Eur(d.Disposals.TaxableNetEur) + " EUR"),
                        ("Summe steuerfrei nach Frist (Netto)", ReportFormat.Eur(d.Disposals.TaxFreeNetEur) + " EUR"),
                    ]));
                    col.Item().PaddingTop(4).Text(ReportFormat.FeeNote).FontSize(8).Italic();
                });
            });

            if (d.FuturesMonthRows.Count > 0)
            {
                doc.Page(page =>
                {
                    Setup(page, d);
                    page.Content().Column(col =>
                    {
                        col.Spacing(4);
                        col.Item().Text("Termingeschäfte (Futures) je Monat").FontSize(16).Bold();
                        col.Item().Text("Beträge in EUR zum Kurs des Buchungstags. Alle einzelnen Buchungen stehen im Excel-Bericht (Blatt „Futures“).").FontSize(8).Italic();
                        col.Item().Element(e => Table(e, ["Konto", "Monat", "Buchungen", "Realisiert EUR", "Funding EUR", "Gebühren EUR", "Liquidationen EUR", "Ergebnis EUR"],
                            [1.6f, 0.9f, 0.9f, 1.2f, 1.2f, 1.2f, 1.2f, 1.2f],
                            d.FuturesMonthRows.Select(m => new[]
                            {
                                m.Account, m.Month, m.Records.ToString(ReportFormat.De), ReportFormat.Eur(m.RealizedEur), ReportFormat.Eur(m.FundingEur),
                                ReportFormat.Eur(m.FeesEur), ReportFormat.Eur(m.LiquidationEur), ReportFormat.Eur(m.NetEur),
                            }).ToList(), rightAligned: [2, 3, 4, 5, 6, 7]));
                    });
                });
            }

            doc.Page(page =>
            {
                Setup(page, d);
                page.Content().Column(col =>
                {
                    col.Spacing(4);
                    col.Item().Text("Laufende Einkünfte (§ 22 Nr. 3 EStG)").FontSize(16).Bold();
                    if (d.Incomes.Count == 0) col.Item().Text("Keine laufenden Einkünfte in diesem Jahr.");
                    else
                        col.Item().Element(e => Table(e, ["Datum", "Asset", "Konto", "Menge", "Wert EUR", "Art", "Zählt", "Kursquelle", "Transaktion"], [1, 1, 1.4f, 1.3f, 1, 1.4f, 0.7f, 1.2f, 2],
                            d.Incomes.Select(i => new[]
                            {
                                ReportFormat.Date(i.Date), i.Asset, i.Account, ReportFormat.Qty(i.Quantity), ReportFormat.Eur(i.ValueEur), i.Kind,
                                ReportFormat.YesNo(i.CountsAsIncome), i.PriceSource, i.TransactionId,
                            }).ToList(), rightAligned: [3, 4]));

                    col.Item().PaddingTop(12).Text("Bestandsliste zum 31.12.").FontSize(16).Bold();
                    if (d.Holdings.Count == 0) col.Item().Text("Kein Bestand.");
                    else
                        col.Item().Element(e => Table(e, ["Konto", "Asset", "Angeschafft", "Restmenge", "Restkosten EUR", "Regime", "Steuerfrei ab"], [1.5f, 1, 1.1f, 1.3f, 1.2f, 0.8f, 1.1f],
                            d.Holdings.Select(h => new[]
                            {
                                h.Account, h.Asset, ReportFormat.Date(h.Acquired), ReportFormat.Qty(h.Quantity), ReportFormat.Eur(h.CostEur), h.Regime, ReportFormat.Date(h.TaxFreeFrom),
                            }).ToList(), rightAligned: [3, 4]));
                });
            });

            doc.Page(page =>
            {
                Setup(page, d);
                page.Content().Column(col =>
                {
                    col.Spacing(4);
                    col.Item().Text("Transfers zwischen eigenen Konten").FontSize(16).Bold();
                    col.Item().Text(ReportFormat.TransferNote).FontSize(8).Italic();
                    if (d.TransferRows.Count == 0) col.Item().Text("Keine Transfers zwischen eigenen Konten in diesem Jahr.");
                    else
                        col.Item().Element(e => Table(e, ["Datum", "Asset", "Von", "Nach", "Gesendet", "Angekommen", "Netzwerkgebühr", "Zuordnung", "Auszahlung (ID)", "Eingang (ID)"],
                            [0.8f, 0.6f, 1.1f, 1.1f, 1f, 1f, 0.9f, 2.4f, 1.5f, 1.5f],
                            d.TransferRows.Select(t => new[]
                            {
                                ReportFormat.Berlin(t.AtUtc), t.Asset, t.From, t.To, ReportFormat.Qty(t.Sent), ReportFormat.Qty(t.Received), ReportFormat.Qty(t.NetworkFee),
                                t.Matching, t.OutId, t.InId,
                            }).ToList(), rightAligned: [4, 5, 6]));

                    col.Item().PaddingTop(12).Text("Bestandsentwicklung je Konto und Coin").FontSize(16).Bold();
                    col.Item().Text(ReportFormat.MovementNote).FontSize(8).Italic();
                    if (d.MovementRows.Count == 0) col.Item().Text("Keine Kryptobestände.");
                    else
                        col.Item().Element(e => Table(e,
                            ["Konto", "Asset", "Anfang 01.01.", "Käufe/Tausch +", "Zuflüsse +", "Einzahl. +", "Verkäufe/Tausch −", "Auszahl. −", "Gebühren −", "Futures ±", "Ende 31.12.", "laut Berechnung", "Hinweis"],
                            [1.1f, 0.6f, 1f, 1f, 0.9f, 0.9f, 1f, 0.9f, 0.9f, 0.9f, 1f, 1f, 2.2f],
                            d.MovementRows.Select(m => new[]
                            {
                                m.Account, m.Asset, ReportFormat.Qty(m.Opening), ReportFormat.Qty(m.Bought), ReportFormat.Qty(m.Inflows), ReportFormat.Qty(m.Deposits),
                                ReportFormat.Qty(m.Sold), ReportFormat.Qty(m.Withdrawals), ReportFormat.Qty(m.Fees), ReportFormat.Qty(m.Futures), ReportFormat.Qty(m.Closing),
                                ReportFormat.Qty(m.CalculatedQuantity), m.Note ?? "",
                            }).ToList(), rightAligned: [2, 3, 4, 5, 6, 7, 8, 9, 10, 11]));

                    if (d.OpeningRows.Count > 0)
                    {
                        col.Item().PaddingTop(12).Text("Bestände ohne Kaufbeleg").FontSize(16).Bold();
                        col.Item().Text(ReportFormat.OpeningNote).FontSize(8).Italic();
                        col.Item().Element(e => Table(e, ["Konto", "Asset", "Menge", "Erster Nachweis", "Angesetztes Kaufdatum", "Kosten EUR", "Grundlage"],
                            [1.2f, 0.6f, 1.1f, 0.9f, 1.1f, 0.9f, 4f],
                            d.OpeningRows.Select(o => new[]
                            {
                                o.Account, o.Asset, ReportFormat.Qty(o.Quantity), ReportFormat.Date(o.HeldOn), ReportFormat.Date(o.Acquired), ReportFormat.Eur(o.CostEur), o.Basis,
                            }).ToList(), rightAligned: [2, 5]));
                    }

                    if (d.SpecialRows.Count > 0)
                    {
                        col.Item().PaddingTop(12).Text("Besondere Vorgänge").FontSize(16).Bold();
                        col.Item().Text(ReportFormat.SpecialNote).FontSize(8).Italic();
                        col.Item().Element(e => Table(e, ["Datum", "Konto", "Vorgang", "Coins", "Behandlung", "Vermerk der Quelle", "Transaktion"],
                            [0.8f, 1.1f, 1.1f, 1.6f, 3f, 2f, 1.4f],
                            d.SpecialRows.Select(s => new[] { ReportFormat.Date(s.Date), s.Account, s.Label, s.Assets, s.Treatment, s.Note ?? "", s.TransactionId }).ToList()));
                    }

                    if (d.ReportedRows.Count > 0)
                    {
                        col.Item().PaddingTop(12).Text("Abgleich mit Meldungen der Anbieter").FontSize(16).Bold();
                        col.Item().Text(ReportFormat.ReportedNote).FontSize(8).Italic();
                        col.Item().Element(e => Table(e, ["Konto", "Coin", "Gruppe", "Buchungen", "Menge", "Summe EUR"], [1.4f, 0.8f, 3f, 0.9f, 1.4f, 1.2f],
                            d.ReportedRows.Select(r => new[]
                            {
                                r.Account, r.Asset, r.Label, r.Count.ToString(ReportFormat.De), ReportFormat.Qty(r.Quantity), ReportFormat.EurOrUnknown(r.ValueEur),
                            }).ToList(), rightAligned: [3, 4, 5]));
                    }

                    col.Item().PaddingTop(12).Text("Nicht-Krypto-Buchungen (nicht Teil dieser Berechnung)").FontSize(16).Bold();
                    col.Item().Text(ReportFormat.NonCryptoNote).FontSize(8).Italic();
                    if (d.NonCryptoRows.Count == 0) col.Item().Text("Keine Buchungen ohne Krypto-Bezug in diesem Jahr.");
                    else
                        col.Item().Element(e => Table(e, ["Konto", "Bereich", "Buchungen", "Euro-Eingänge", "Euro-Ausgänge"],
                            [1.4f, 3f, 0.8f, 1.1f, 1.1f],
                            d.NonCryptoRows.Select(r => new[]
                            {
                                r.Account, r.Category, r.Count.ToString(ReportFormat.De), ReportFormat.Eur(r.EurInEur), ReportFormat.Eur(r.EurOutEur),
                            }).ToList(), rightAligned: [2, 3, 4]));
                });
            });

            if (!scoped)
            {
                doc.Page(page =>
                {
                    Setup(page, d);
                    page.Content().Column(col =>
                    {
                        col.Spacing(4);
                        col.Item().Text("Kursnachweis").FontSize(16).Bold();
                        col.Item().Text(ReportFormat.PriceNote).FontSize(8).Italic();
                        if (d.PriceRows.Count == 0) col.Item().Text("Alle Buchungen des Jahres lauten auf EUR; es wurden keine Kurse benötigt.");
                        else
                            col.Item().Element(e => Table(e, ["Asset", "Kursdatum", "EUR je Einheit", "Quelle", "Verwendungen", "Erste Verwendung", "Letzte Verwendung"],
                                [0.8f, 1.3f, 1.1f, 2f, 0.8f, 1f, 1f],
                                d.PriceRows.Select(p => new[]
                                {
                                    p.Asset, p.QuotedAtUtc is { } q ? ReportFormat.Stamp(q) : "–", p.EurPrice.ToString("#,##0.00##########", ReportFormat.De), p.Source,
                                    p.Uses.ToString(ReportFormat.De), ReportFormat.Berlin(p.FirstUseUtc), ReportFormat.Berlin(p.LastUseUtc),
                                }).ToList(), rightAligned: [2, 4]));
                    });
                });
            }

            doc.Page(page =>
            {
                Setup(page, d);
                page.Content().Column(col =>
                {
                    col.Spacing(4);
                    col.Item().Text("Manuelle Korrekturen und Entscheidungen (Audit-Log)").FontSize(16).Bold();
                    if (scoped) col.Item().Text("Korrekturen und Entscheidungen stehen im Gesamtreport.");
                    else if (d.Audit.Count == 0) col.Item().Text("Keine manuellen Korrekturen.");
                    else
                        col.Item().Element(e => Table(e, ["Zeitpunkt", "Objekt", "Begründung"], [1.4f, 1.2f, 4],
                            d.Audit.Select(a => new[] { ReportFormat.Stamp(a.AtUtc), a.Entity, a.Reason }).ToList()));

                    col.Item().PaddingTop(12).Text("Anhang: importierte Quellen").FontSize(16).Bold();
                    if (d.Sources.Count == 0) col.Item().Text("Keine Importe.");
                    else
                        col.Item().Element(e => Table(e, ["Quelle", "Datei", "SHA-256", "Zeitraum"], [1.2f, 2, 4, 1.8f],
                            d.Sources.Select(s => new[]
                            {
                                s.Source, s.FileName, s.FileHash,
                                (s.From is { } f ? ReportFormat.Berlin(f) : "–") + " bis " + (s.To is { } t ? ReportFormat.Berlin(t) : "–"),
                            }).ToList()));
                });
            });

            doc.Page(page =>
            {
                Setup(page, d);
                page.Content().Column(col =>
                {
                    col.Spacing(4);
                    col.Item().Text("Verfahrensdokumentation – so wurde gerechnet").FontSize(16).Bold();
                    foreach (var section in d.ProcedureSections)
                    {
                        col.Item().PaddingTop(6).Text(section.Title).Bold();
                        foreach (var paragraph in section.Paragraphs) col.Item().Text(paragraph);
                    }
                });
            });
        }).GeneratePdf();
    }

    private static IEnumerable<string> Contents(TaxReportData d)
    {
        var scoped = d.Scope is not null;
        yield return scoped ? "Beitrag dieses Kontos" : "Zusammenfassung zum Eintragen";
        yield return "Kontenverzeichnis";
        if (!scoped && d.AccountRows.Count > 0) yield return "Aufschlüsselung je Konto";
        yield return "Einzelaufstellung aller Veräußerungen";
        if (d.FuturesMonthRows.Count > 0) yield return "Futures je Monat";
        yield return "Laufende Einkünfte";
        yield return "Bestand zum 31.12.";
        yield return "Transfers zwischen eigenen Konten";
        yield return "Bestandsentwicklung";
        if (d.OpeningRows.Count > 0) yield return "Bestände ohne Kaufbeleg";
        if (d.SpecialRows.Count > 0) yield return "Besondere Vorgänge";
        if (d.ReportedRows.Count > 0) yield return "Abgleich mit Meldungen der Anbieter";
        yield return "Nicht-Krypto-Buchungen (getrennt, nicht Teil der Berechnung)";
        if (!scoped) yield return "Kursnachweis";
        yield return "Korrekturen und Entscheidungen";
        yield return "Importierte Quellen";
        yield return "Verfahrensdokumentation";
    }

    private static void Setup(PageDescriptor page, TaxReportData d)
    {
        var c = d.Cover;
        page.Size(PageSizes.A4.Landscape());
        page.Margin(28);
        page.DefaultTextStyle(t => t.FontSize(9));
        page.Footer().Row(r =>
        {
            r.RelativeItem().Text($"{ReportFormat.Title(d)} · {(c.IsDraft ? "ENTWURF" : "final")} · Hash {c.InputHash[..12]} · {ReportFormat.Disclaimer}").FontSize(7);
            r.AutoItem().Text(t => { t.Span("Seite ").FontSize(7); t.CurrentPageNumber().FontSize(7); t.Span(" von ").FontSize(7); t.TotalPages().FontSize(7); });
        });
    }

    private static void Heading(ColumnDescriptor col, string text) => col.Item().PaddingTop(8).Text(text).Bold();

    private static void KeyValues(IContainer container, IReadOnlyList<(string Label, string Value)> rows) =>
        container.Table(t =>
        {
            t.ColumnsDefinition(c => { c.RelativeColumn(3); c.RelativeColumn(4); });
            foreach (var (label, value) in rows)
            {
                t.Cell().PaddingVertical(1).Text(label).SemiBold();
                t.Cell().PaddingVertical(1).Text(value);
            }
        });

    private static void Table(IContainer container, string[] headers, float[] widths, IReadOnlyList<string[]> rows, int[]? rightAligned = null)
    {
        var right = rightAligned ?? [];
        container.Table(t =>
        {
            t.ColumnsDefinition(c => { foreach (var w in widths) c.RelativeColumn(w); });
            t.Header(h =>
            {
                for (var i = 0; i < headers.Length; i++)
                {
                    var cell = h.Cell().Background(Colors.Grey.Lighten2).Padding(2);
                    (right.Contains(i) ? cell.AlignRight() : cell).Text(headers[i]).Bold().FontSize(7);
                }
            });
            uint line = 0;
            foreach (var row in rows)
            {
                line++;
                for (var i = 0; i < row.Length; i++)
                {
                    var cell = t.Cell().Row(line).Column((uint)i + 1).Padding(2);
                    (right.Contains(i) ? cell.AlignRight() : cell).Text(row[i]).FontSize(7);
                }

                // Ein Strich je Zeile statt je Zelle: sieht gleich aus und spart beim Zeichnen.
                t.Cell().Row(line).Column(1).ColumnSpan((uint)widths.Length).BorderBottom(0.25f).BorderColor(Colors.Grey.Lighten1);
            }
        });
    }
}
