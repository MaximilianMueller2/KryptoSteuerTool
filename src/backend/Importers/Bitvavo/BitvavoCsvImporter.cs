using System.Globalization;
using System.Text;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Common;

namespace KryptoSteuer.Importers.Bitvavo;

/// <summary>
/// Bitvavo-Transaktionsexport (Web: Profil → Transaktionsverlauf → Exportieren → CSV). Spalten:
/// <c>Timezone, Date, Time, Type, Currency, Amount, Quote Currency, Quote Price, Received / Paid Currency, Received / Paid Amount,
/// Fee currency, Fee amount, Status, Transaction ID, Address</c>.
/// Besonderheiten: Zeit in der Zeitzone der Spalte <c>Timezone</c> (meist Europe/Amsterdam); Verkäufe und Auszahlungen mit negativer Menge;
/// bei Käufen ist <c>Received / Paid Amount</c> der bezahlte Betrag inklusive Gebühr, bei Verkäufen der Erlös nach Abzug der Gebühr.
/// Gebucht wird wie bei Trade Republic: Hauptbein brutto (Menge mal Kurs), Gebühr als eigenes Bein. Annahmen: docs/04-importe.md.
/// </summary>
public sealed class BitvavoCsvImporter : IImporter
{
    public const string SourceName = "bitvavo-csv";

    private static readonly string[] RequiredColumns =
    [
        "Timezone", "Date", "Time", "Type", "Currency", "Amount", "Quote Currency", "Quote Price",
        "Received / Paid Currency", "Received / Paid Amount", "Fee currency", "Fee amount", "Status", "Transaction ID",
    ];

    /// <summary>Abgeschlossene Buchungen; alles andere (z. B. Canceled, Pending) bleibt als Ignored gespeichert.</summary>
    private static readonly HashSet<string> DoneStatus = new(StringComparer.OrdinalIgnoreCase) { "Completed", "Distributed", "Filled" };

    /// <summary>Endgültig nicht ausgeführt. Jeder andere Status kann sich noch ändern; die Zeile bekommt dann eine eigene Kennung.</summary>
    private static readonly HashSet<string> FinalStatus = new(DoneStatus, StringComparer.OrdinalIgnoreCase)
        { "Canceled", "Cancelled", "Rejected", "Failed", "Expired" };

    private static readonly string[] TimeFormats = ["yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm:ss.FFFFFFF", "yyyy-MM-dd HH:mm"];

    public string Source => SourceName;
    public IReadOnlyList<SourceId> TwinsOf(string externalId) => [new(BitvavoApiImporter.SourceName, externalId)];

    public AccountPreset Preset { get; } = new("Bitvavo", "Bitvavo", AccountType.Exchange, "NL");

    public bool CanHandle(ImportInput input)
    {
        var header = CsvReader.Read(input.Content).FirstOrDefault();
        return header is not null && RequiredColumns.All(c => IndexOf(header, c) >= 0);
    }

    public IEnumerable<RawRecord> Parse(ImportInput input, ImportContext context)
    {
        CsvRow? header = null;
        foreach (var row in CsvReader.Read(input.Content))
        {
            if (header is null)
            {
                header = row;
                var missing = RequiredColumns.Where(c => IndexOf(row, c) < 0).ToList();
                if (missing.Count > 0)
                {
                    context.AddError(row.LineNumber, $"Spalten fehlen: {string.Join(", ", missing)}.");
                    yield break;
                }

                continue;
            }

            if (row.Fields.All(f => f.Trim().Length == 0)) continue;
            context.RowsRead++;
            if (row.Fields.Count < RequiredColumns.Length)
            {
                context.AddError(row.LineNumber, $"{row.Fields.Count} Spalten statt {header.Fields.Count}.");
                continue;
            }

            var id = Field(header, row, "Transaction ID").Trim();
            var status = Field(header, row, "Status").Trim();
            var open = FinalStatus.Contains(status) ? "" : $":{status.ToLowerInvariant()}";
            var payload = header.RawText + "\n" + row.RawText;
            yield return new RawRecord
            {
                Source = Source,
                // Ohne Transaktions-ID erkennt der Inhalts-Hash doppelte Zeilen.
                ExternalId = id.Length > 0 ? $"bitvavo:{id}{open}" : null,
                Payload = payload,
                FileHash = context.FileHash,
                ContentHash = IdempotencyKey.Sha256Hex(payload),
                LineNumber = row.LineNumber,
                ImportRunId = context.ImportRunId,
                ImportedAtUtc = context.ImportedAtUtc,
            };
        }
    }

    public IReadOnlyList<Transaction> Normalize(RawRecord record, ImportContext context)
    {
        var rows = CsvReader.Read(Encoding.UTF8.GetBytes(record.Payload)).ToList();
        var header = rows[0];
        var row = rows[1];
        string F(string column) => Field(header, row, column).Trim();

        var type = F("Type").ToLowerInvariant();
        var time = Timestamp(F("Timezone"), F("Date"), F("Time"));
        var currency = F("Currency").ToUpperInvariant();
        var amount = Dec(F("Amount"), "Amount") ?? throw new ImportRowException("Spalte Amount ist leer.");
        var paidCurrency = F("Received / Paid Currency").ToUpperInvariant();
        var paid = Dec(F("Received / Paid Amount"), "Received / Paid Amount");
        var feeCurrency = F("Fee currency").ToUpperInvariant();
        var fee = Math.Abs(Dec(F("Fee amount"), "Fee amount") ?? 0m);
        var b = new ImportTxBuilder(record, context);

        if (!DoneStatus.Contains(F("Status")))
            return b.One(b.Ignored(time, type, $"Status {F("Status")} (nicht ausgeführt)"));
        if (currency.Length == 0) throw new ImportRowException("Spalte Currency ist leer.");

        List<TransactionLeg> WithFee(List<TransactionLeg> legs)
        {
            if (fee > 0 && feeCurrency.Length > 0) legs.Add(b.Leg(feeCurrency, fee, LegDirection.Out, isFee: true));
            return legs;
        }

        switch (type)
        {
            case "buy":
            {
                if (paid is null || paidCurrency.Length == 0) throw new ImportRowException("Kauf ohne bezahlten Betrag.");
                // Bezahlt wurde inklusive Gebühr; das Hauptbein ist der Betrag vor Gebühr.
                var gross = Math.Abs(paid.Value) - (feeCurrency == paidCurrency ? fee : 0m);
                if (Math.Abs(amount) == 0 || gross <= 0) throw new ImportRowException("Menge und Betrag müssen größer als 0 sein.");
                var legs = WithFee([b.Leg(currency, Math.Abs(amount), LegDirection.In), b.Leg(paidCurrency, gross, LegDirection.Out)]);
                return b.One(b.Build(IsFiat(paidCurrency) ? TransactionType.Buy : TransactionType.Trade, time, legs, note: $"Kauf {currency}"));
            }

            case "sell":
            {
                if (paid is null || paidCurrency.Length == 0) throw new ImportRowException("Verkauf ohne Erlös.");
                // Gutgeschrieben wurde nach Abzug der Gebühr; das Hauptbein ist der Erlös vor Gebühr.
                var gross = Math.Abs(paid.Value) + (feeCurrency == paidCurrency ? fee : 0m);
                if (Math.Abs(amount) == 0 || gross <= 0) throw new ImportRowException("Menge und Betrag müssen größer als 0 sein.");
                var legs = WithFee([b.Leg(currency, Math.Abs(amount), LegDirection.Out), b.Leg(paidCurrency, gross, LegDirection.In)]);
                return b.One(b.Build(IsFiat(paidCurrency) ? TransactionType.Sell : TransactionType.Trade, time, legs, note: $"Verkauf {currency}"));
            }

            case "deposit":
                return b.One(b.Build(TransactionType.Deposit, time, [b.Leg(currency, Math.Abs(amount), LegDirection.In)],
                    note: IsFiat(currency) ? "Einzahlung Guthaben" : $"Einzahlung {currency}"));

            case "withdrawal":
                return b.One(b.Build(TransactionType.Withdrawal, time, WithFee([b.Leg(currency, Math.Abs(amount), LegDirection.Out)]),
                    note: IsFiat(currency) ? "Auszahlung Guthaben" : $"Auszahlung {currency}"));

            case "staking":
                if (amount <= 0) throw new ImportRowException("Staking-Ertrag muss größer als 0 sein.");
                // Der Euro-Wert kommt aus der Kursliste (Marktwert bei Zufluss); fehlt er, entsteht ein Befund.
                return b.One(b.Build(TransactionType.Staking, time, [b.Leg(currency, amount, LegDirection.In)], note: $"Staking {currency}"));

            default:
                var other = amount == 0 ? [] : new List<TransactionLeg> { b.Leg(currency, Math.Abs(amount), amount > 0 ? LegDirection.In : LegDirection.Out) };
                return b.One(b.Review(time, type, other, $"Unbekannte Buchungsart '{type}' ({currency} {amount.ToString(CultureInfo.InvariantCulture)})"));
        }
    }

    private static bool IsFiat(string symbol) => symbol is "EUR" or "USD" or "GBP" or "CHF";

    /// <summary>Lokale Zeit der angegebenen Zeitzone nach UTC; Sommer- und Winterzeit über die Zeitzonendaten des Systems.</summary>
    private static DateTimeOffset Timestamp(string zone, string date, string time)
    {
        if (!DateTime.TryParseExact($"{date} {time}", TimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
            throw new ImportRowException($"Ungültiges Datum '{date} {time}'.");
        TimeZoneInfo tz;
        try
        {
            tz = TimeZoneInfo.FindSystemTimeZoneById(zone.Length == 0 ? "Europe/Amsterdam" : zone);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            throw new ImportRowException($"Unbekannte Zeitzone '{zone}'.");
        }

        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), tz), TimeSpan.Zero);
    }

    private static decimal? Dec(string value, string column) =>
        value.Length == 0 ? null
        : decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d
        : throw new ImportRowException($"Spalte {column}: '{value}' ist keine Zahl.");

    private static int IndexOf(CsvRow header, string column)
    {
        for (var i = 0; i < header.Fields.Count; i++)
            if (header.Fields[i].Trim().Equals(column, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    private static string Field(CsvRow header, CsvRow row, string column)
    {
        var i = IndexOf(header, column);
        return i >= 0 && i < row.Fields.Count ? row.Fields[i] : string.Empty;
    }
}
