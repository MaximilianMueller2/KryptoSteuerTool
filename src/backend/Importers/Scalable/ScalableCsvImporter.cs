using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Application.Securities;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Common;

namespace KryptoSteuer.Importers.Scalable;

/// <summary>
/// Scalable-Capital-Transaktionsexport (Web: Transaktionen → CSV). Spalten: <c>date;time;status;reference;description;assetType;type;isin;
/// shares;price;amount;fee;tax;currency</c>, deutsches Zahlenformat, Uhrzeit in deutscher Zeit. Der Aufbau ist nicht mit einer echten Datei
/// geprüft (docs/04-importe.md); deshalb wird jeder Kauf und Verkauf gegen Menge mal Kurs gerechnet und alles Unbekannte vorgemerkt.
/// </summary>
public sealed partial class ScalableCsvImporter : IImporter
{
    public const string SourceName = "scalable-csv";
    private const string Eur = "EUR";
    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    private static readonly string[] RequiredColumns =
        ["date", "time", "status", "reference", "description", "assetType", "type", "isin", "shares", "price", "amount", "fee", "tax", "currency"];

    private static readonly HashSet<string> Done = new(StringComparer.OrdinalIgnoreCase) { "Executed", "Settled", "Completed" };
    private static readonly HashSet<string> Dropped = new(StringComparer.OrdinalIgnoreCase) { "Cancelled", "Canceled", "Rejected", "Expired", "Failed" };

    public string Source => SourceName;
    public AccountPreset Preset { get; } = new("Scalable Capital", "Scalable", AccountType.Broker, "DE");

    public bool CanHandle(ImportInput input)
    {
        var header = CsvReader.Read(input.Content).FirstOrDefault();
        return header is not null && RequiredColumns.All(c => IndexOf(header, c) >= 0);
    }

    public IEnumerable<RawRecord> Parse(ImportInput input, ImportContext context)
    {
        CsvRow? header = null;
        var cryptoProducts = 0;
        foreach (var row in CsvReader.Read(input.Content))
        {
            if (header is null)
            {
                header = row;
                var missing = RequiredColumns.Where(c => IndexOf(row, c) < 0).ToList();
                if (missing.Count == 0) continue;
                context.AddError(row.LineNumber, $"Spalten fehlen: {string.Join(", ", missing)}.");
                yield break;
            }

            if (row.Fields.All(f => f.Trim().Length == 0)) continue;
            context.RowsRead++;
            if (row.Fields.Count != header.Fields.Count)
            {
                context.AddError(row.LineNumber, $"{row.Fields.Count} Spalten statt {header.Fields.Count}.");
                continue;
            }

            string F(string column) => Field(header, row, column).Trim();
            if (F("assetType").Equals("Security", StringComparison.OrdinalIgnoreCase) && CryptoName().IsMatch(F("description"))) cryptoProducts++;

            // Eine Referenz kann mehrere Zeilen haben (z. B. Verkauf und Steuer). Ein offener Auftrag bekommt eine eigene Kennung,
            // damit die spätere Ausführung nicht als Duplikat gilt.
            var status = F("status");
            var open = Done.Contains(status) || Dropped.Contains(status) ? "" : $":{status.ToLowerInvariant()}";
            var reference = F("reference");
            var payload = header.RawText + "\n" + row.RawText;
            yield return new RawRecord
            {
                Source = Source,
                ExternalId = reference.Length > 0 ? $"scalable:{reference}:{F("type").ToLowerInvariant()}:{F("amount")}{open}" : null,
                Payload = payload,
                FileHash = context.FileHash,
                ContentHash = IdempotencyKey.Sha256Hex(payload),
                LineNumber = row.LineNumber,
                ImportRunId = context.ImportRunId,
                ImportedAtUtc = context.ImportedAtUtc,
            };
        }

        if (cryptoProducts > 0)
            context.AddWarning(
                $"{cryptoProducts} Zeilen sehen nach börsengehandelten Krypto-Produkten (ETP/ETN) aus. Die App speichert sie als Wertpapiere und rechnet " +
                "sie nicht in den Krypto-Gewinn ein. Je nach Produkt gelten andere Steuerregeln; richte dich nach der Steuerbescheinigung von Scalable.");
    }

    public IReadOnlyList<Transaction> Normalize(RawRecord record, ImportContext context)
    {
        var rows = CsvReader.Read(Encoding.UTF8.GetBytes(record.Payload)).ToList();
        var (header, row) = (rows[0], rows[1]);
        string F(string column) => Field(header, row, column).Trim();

        var type = F("type");
        var assetType = F("assetType");
        var status = F("status");
        var name = F("description");
        var isin = F("isin").ToUpperInvariant();
        var time = Timestamp(F("date"), F("time"));
        var b = new ImportTxBuilder(record, context);

        if (Dropped.Contains(status)) return b.One(b.Ignored(time, type, $"Status {status} (nicht ausgeführt)"));
        if (!Done.Contains(status)) return b.One(b.Ignored(time, type, $"Status {status} (noch offen, beim nächsten Export erneut enthalten)"));

        var currency = F("currency");
        if (currency.Length > 0 && !currency.Equals(Eur, StringComparison.OrdinalIgnoreCase))
            throw new ImportRowException($"Währung '{currency}' wird nicht unterstützt (nur EUR).");

        var shares = Math.Abs(Dec(F("shares"), "shares") ?? 0m);
        var price = Dec(F("price"), "price");
        var signed = Dec(F("amount"), "amount");
        var amount = Math.Abs(signed ?? 0m);
        var fee = Math.Abs(Dec(F("fee"), "fee") ?? 0m);
        var tax = Dec(F("tax"), "tax") ?? 0m;
        var result = new List<Transaction>();

        TransactionLeg Cash(decimal value, LegDirection direction, bool isFee = false) => b.Leg(Eur, AssetClass.Fiat, null, null, value, direction, isFee);
        TransactionLeg Security(LegDirection direction) => b.Leg(isin, ClassOf(name), name.Length > 0 ? name : null, isin, shares, direction);
        void AddTax()
        {
            if (tax != 0)
                result.Add(b.Build(TransactionType.Tax, time, [Cash(Math.Abs(tax), LegDirection.Out)],
                    tax > 0 ? TransactionStatus.Ok : TransactionStatus.NeedsReview,
                    tax > 0 ? $"{name}: Steuer einbehalten" : $"{name}: Steuer mit negativem Vorzeichen, bitte prüfen (Erstattung?)", ":tax"));
        }

        var isSecurity = assetType.Equals("Security", StringComparison.OrdinalIgnoreCase);
        var isCash = assetType.Equals("Cash", StringComparison.OrdinalIgnoreCase);
        switch (type.ToLowerInvariant())
        {
            case "buy" or "savings plan" or "sell" when isSecurity:
            {
                if (isin.Length == 0 || shares == 0 || amount == 0) throw new ImportRowException("ISIN, Stückzahl und Betrag sind Pflicht.");
                var buy = !type.Equals("sell", StringComparison.OrdinalIgnoreCase);
                var taxed = Math.Abs(tax);
                var (gross, plausible) = GrossAmount.Choose(price * shares,
                    buy ? [amount, amount - fee] : [amount, amount + fee, amount + taxed, amount + fee + taxed]);
                var legs = new List<TransactionLeg>
                {
                    Security(buy ? LegDirection.In : LegDirection.Out),
                    Cash(gross, buy ? LegDirection.Out : LegDirection.In),
                };
                if (fee > 0) legs.Add(Cash(fee, LegDirection.Out, isFee: true));
                var what = $"{(buy ? "Kauf" : "Verkauf")} {name}";
                result.Add(b.Build(buy ? TransactionType.Buy : TransactionType.Sell, time, legs,
                    plausible ? TransactionStatus.Ok : TransactionStatus.NeedsReview,
                    plausible ? what : $"{what}: Der Betrag passt nicht zu Menge mal Kurs, bitte prüfen"));
                AddTax();
                return result;
            }

            case "distribution" when signed > 0:
                result.Add(b.Build(TransactionType.Dividend, time, [Cash(amount, LegDirection.In)], note: $"Ausschüttung {name}"));
                AddTax();
                return result;

            case "interest" when isCash && signed > 0:
                result.Add(b.Build(TransactionType.Interest, time, [Cash(amount, LegDirection.In)], note: "Zinsen auf Guthaben"));
                AddTax();
                return result;

            case "deposit" when isCash && signed > 0:
                return b.One(b.Build(TransactionType.Deposit, time, [Cash(amount, LegDirection.In)], note: "Einzahlung auf das Verrechnungskonto"));

            case "withdrawal" when isCash && signed < 0:
                return b.One(b.Build(TransactionType.Withdrawal, time, [Cash(amount, LegDirection.Out)], note: "Auszahlung vom Verrechnungskonto"));

            case "fee" when signed < 0:
                return b.One(b.Build(TransactionType.Fee, time, [Cash(amount, LegDirection.Out)], note: name.Length > 0 ? name : "Gebühr"));
        }

        // Auch direkter Krypto-Handel landet hier: wie der Export ihn darstellt, ist nicht bekannt.
        return b.One(b.Review(time, $"{assetType}/{type}", amount == 0 ? [] : [Cash(amount, signed > 0 ? LegDirection.In : LegDirection.Out)],
            $"Unbekannte Buchungsart {assetType}/{type}: {name}".TrimEnd(' ', ':')));
    }

    /// <summary>Papier und Vorgang einer Rohzeile für die Steuer auf Wertpapiere; <c>null</c> ohne ISIN.</summary>
    public static SecurityRow? SecurityRowOf(RawRecord record)
    {
        var rows = CsvReader.Read(Encoding.UTF8.GetBytes(record.Payload)).ToList();
        string F(string column) => Field(rows[0], rows[1], column).Trim();
        var isin = F("isin").ToUpperInvariant();
        if (isin.Length == 0) return null;
        var name = F("description");
        decimal? shares;
        try { shares = Dec(F("shares"), "shares"); }
        catch (ImportRowException) { shares = null; }
        return new(record.Id, isin, name.Length > 0 ? name : null, ClassOf(name), shares is 0m ? null : shares, F("type"));
    }

    /// <summary>Der Export nennt nur „Security“; ETF und ETC/ETN sind am Namen erkennbar.</summary>
    private static AssetClass ClassOf(string name) =>
        EtfName().IsMatch(name) ? AssetClass.Etf : EtnName().IsMatch(name) ? AssetClass.Etn : AssetClass.Stock;

    [GeneratedRegex(@"\b(ETF|UCITS)\b", RegexOptions.IgnoreCase)]
    private static partial Regex EtfName();

    [GeneratedRegex(@"\b(ETN|ETC|ETP)\b", RegexOptions.IgnoreCase)]
    private static partial Regex EtnName();

    [GeneratedRegex(@"\b(bitcoin|btc|ethereum|ether|solana|ripple|xrp|cardano|polkadot|crypto|krypto)\b", RegexOptions.IgnoreCase)]
    private static partial Regex CryptoName();

    [GeneratedRegex(@"^[+-]?\d{1,3}(\.\d{3})+$")]
    private static partial Regex GroupedInteger();

    private static DateTimeOffset Timestamp(string date, string time)
    {
        if (DateOnly.TryParseExact(date, ["yyyy-MM-dd", "dd.MM.yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            && TimeOnly.TryParseExact(time.Length == 0 ? "00:00:00" : time, ["HH:mm:ss", "HH:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var t))
            return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(d.ToDateTime(t), Berlin), TimeSpan.Zero);
        throw new ImportRowException($"Ungültiges Datum '{date} {time}'.");
    }

    /// <summary>Deutsches Zahlenformat („1.234,56“); ein einzelner Punkt vor drei Ziffern trennt Tausender.</summary>
    private static decimal? Dec(string text, string column)
    {
        if (text.Length == 0) return null;
        var normalized = text.Contains(',') || GroupedInteger().IsMatch(text) ? text.Replace(".", "").Replace(',', '.') : text;
        return decimal.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)
            ? v : throw new ImportRowException($"Ungültige Zahl in '{column}': '{text}'.");
    }

    private static int IndexOf(CsvRow header, string column) =>
        header.Fields.ToList().FindIndex(h => string.Equals(h.Trim(), column, StringComparison.OrdinalIgnoreCase));

    private static string Field(CsvRow header, CsvRow row, string column)
    {
        var index = IndexOf(header, column);
        return index < 0 || index >= row.Fields.Count ? string.Empty : row.Fields[index];
    }
}
