using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Common;

namespace KryptoSteuer.Importers.Coinbase;

/// <summary>
/// Transaktionsbericht von Coinbase (Statements → eigener Auszug, CSV). Über der Kopfzeile stehen Titel und Nutzer, einige Spalten hießen früher anders. Ein Umtausch steht in
/// einer Zeile, der erhaltene Coin nur im Text („Converted 0.02 BTC to 0.4 ETH“). Annahmen: docs/04-importe.md.
/// </summary>
public sealed partial class CoinbaseCsvImporter : IImporter
{
    public const string SourceName = "coinbase-csv";

    private static readonly string[]
        Id = ["ID"], At = ["Timestamp"], Kind = ["Transaction Type"], Coin = ["Asset"], Quantity = ["Quantity Transacted"],
        Money = ["Price Currency", "Spot Price Currency"], Subtotal = ["Subtotal"],
        Total = ["Total (inclusive of fees and/or spread)", "Total (inclusive of fees)", "Total"], Fees = ["Fees and/or Spread", "Fees"], Notes = ["Notes"];

    private static readonly string[] TimeFormats = ["yyyy-MM-dd HH:mm:ss 'UTC'", "yyyy-MM-ddTHH:mm:ssZ", "yyyy-MM-ddTHH:mm:ss.FFFFFFFZ"];
    private const decimal Rounding = 0.02m;

    public string Source => SourceName;
    /// <summary>Die Datei nennt Gebühren getrennt und Käufe unter anderen Nummern als die Schnittstelle.</summary>
    public bool MatchesByCoin => true;
    public IReadOnlyList<SourceId> TwinsOf(string externalId) => [new(CoinbaseApiImporter.SourceName, externalId)];
    public AccountPreset Preset { get; } = new("Coinbase", "Coinbase", AccountType.Exchange, "LU");

    private static CsvRow? HeaderOf(IEnumerable<CsvRow> rows) => CsvTable.Header(rows, At, Kind, Coin, Quantity, Money, Notes);

    public bool CanHandle(ImportInput input) => HeaderOf(CsvReader.Read(input.Content)) is not null;

    public IEnumerable<RawRecord> Parse(ImportInput input, ImportContext context)
    {
        var rows = CsvReader.Read(input.Content).ToList();
        if (HeaderOf(rows) is not { } header)
        {
            context.AddError(1, "Die Kopfzeile des Berichts von Coinbase fehlt.");
            yield break;
        }

        var same = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var row in rows.Where(r => r.LineNumber > header.LineNumber && r.Fields.Any(f => f.Trim().Length > 0)))
        {
            context.RowsRead++;
            if (row.Fields.Count < header.Fields.Count)
            {
                context.AddError(row.LineNumber, $"{row.Fields.Count} Spalten statt {header.Fields.Count}.");
                continue;
            }

            var id = CsvTable.Field(header, row, Id);
            var payload = header.RawText.TrimEnd() + "\n" + row.RawText.TrimEnd();
            // Zwei gleiche Zeilen ohne Nummer sind zwei Buchungen.
            var number = same[payload] = same.GetValueOrDefault(payload) + 1;
            yield return new RawRecord
            {
                Source = Source, ExternalId = id.Length > 0 ? $"coinbase:{id}" : null, Payload = payload, FileHash = context.FileHash,
                ContentHash = IdempotencyKey.Sha256Hex(id.Length > 0 || number == 1 ? payload : $"{payload}#{number}"),
                LineNumber = row.LineNumber, ImportRunId = context.ImportRunId, ImportedAtUtc = context.ImportedAtUtc,
            };
        }
    }

    public IReadOnlyList<Transaction> Normalize(RawRecord record, ImportContext context)
    {
        var rows = CsvReader.Read(Encoding.UTF8.GetBytes(record.Payload)).ToList();
        string F(string[] names) => CsvTable.Field(rows[0], rows[1], names);
        var b = new ImportTxBuilder(record, context);

        if (!DateTimeOffset.TryParseExact(F(At), TimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var time))
            throw new ImportRowException($"Ungültiger Zeitpunkt '{F(At)}'.");
        var (kind, coin, notes) = (F(Kind), Name(F(Coin)), F(Notes));
        if (coin.Length == 0) throw new ImportRowException("Spalte Asset ist leer.");
        var signed = CsvTable.Amount(F(Quantity), Quantity[0]) ?? throw new ImportRowException("Spalte Quantity Transacted ist leer.");
        var amount = Math.Abs(signed);
        if (amount == 0) return b.One(b.Ignored(time, kind, "Betrag 0"));

        TransactionLeg In(string c, decimal a, bool fee = false) => Leg(b, c, a, LegDirection.In, fee);
        TransactionLeg Out(string c, decimal a, bool fee = false) => Leg(b, c, a, LegDirection.Out, fee);
        // Ältere Berichte nennen die Menge immer positiv, neuere Abgänge negativ. Die Richtung ergibt sich deshalb aus der Art.
        switch (kind.ToLowerInvariant())
        {
            case "buy" or "advanced trade buy" or "advance trade buy": return b.One(Order(buy: true));
            case "sell" or "advanced trade sell" or "advance trade sell": return b.One(Order(buy: false));
            case "convert": return b.One(Convert());
            case "send": return b.One(b.Build(TransactionType.Withdrawal, time, [Out(coin, amount)], note: $"Auszahlung {coin}"));
            case "receive" or "deposit": return b.One(b.Build(TransactionType.Deposit, time, [In(coin, amount)], note: Fiat.Is(coin) ? "Einzahlung Guthaben" : $"Einzahlung {coin}"));
            case "withdrawal": return b.One(b.Build(TransactionType.Withdrawal, time, [Out(coin, amount)], note: Fiat.Is(coin) ? "Auszahlung Guthaben" : $"Auszahlung {coin}"));
            case "staking income" or "inflation reward": return b.One(b.Build(TransactionType.Staking, time, [In(coin, amount)], note: $"Staking {coin}"));
            case "rewards income" or "reward income" or "interest": return b.One(b.Build(TransactionType.Interest, time, [In(coin, amount)], note: $"Belohnung für Guthaben in {coin}"));
            case "learning reward" or "coinbase earn" or "incentives rewards payout" or "subscription rebate":
                return b.One(b.Build(TransactionType.Bonus, time, [In(coin, amount)], note: "Bonus von Coinbase"));
            case "subscription": return b.One(b.Build(TransactionType.Fee, time, [Out(coin, amount)], note: "Abo bei Coinbase"));
            case "retail staking transfer" or "retail unstaking transfer" or "vault withdrawal":
                return b.One(b.Ignored(time, kind, "Umbuchung zwischen eigenen Konten bei Coinbase"));
            default: return b.One(b.Review(time, kind, [signed < 0 ? Out(coin, amount) : In(coin, amount)], $"Unbekannte Buchungsart '{kind}' bei Coinbase"));
        }

        Transaction Order(bool buy)
        {
            var title = buy ? $"Kauf {coin}" : $"Verkauf {coin}";
            // Preis, Summe und Gebühr stehen in der Landeswährung, auch wenn mit einem anderen Coin bezahlt wurde. Das sagt nur der Text.
            if (Traded().Match(notes) is { Success: true } m && Name(m.Groups[2].Value) is var other && other != Name(F(Money)) && other != coin)
            {
                var value = Read(m.Groups[1].Value);
                return b.Build(Fiat.Is(other) ? buy ? TransactionType.Buy : TransactionType.Sell : TransactionType.Trade, time,
                    buy ? [In(coin, amount), Out(other, value)] : [In(other, value), Out(coin, amount)], TransactionStatus.NeedsReview,
                    $"{title} gegen {other}: Ob der Betrag die Gebühr enthält, sagt die Datei nicht. Bitte prüfen");
            }

            var money = Name(F(Money));
            if (!Fiat.Is(money)) throw new ImportRowException($"Unbekannte Währung '{F(Money)}'.");
            var fee = Math.Abs(CsvTable.Amount(F(Fees), Fees[0]) ?? 0m);
            var total = Absolute(Total);
            var net = Absolute(Subtotal) ?? (total is { } t ? buy ? t - fee : t + fee : null);
            if (net is not > 0) throw new ImportRowException("Kauf oder Verkauf ohne Betrag.");
            var fits = total is not { } whole || Math.Abs((buy ? net.Value + fee : net.Value - fee) - whole) <= Rounding;
            List<TransactionLeg> legs = buy ? [In(coin, amount), Out(money, net.Value)] : [In(money, net.Value), Out(coin, amount)];
            if (fee > 0) legs.Add(Out(money, fee, fee: true));
            return b.Build(buy ? TransactionType.Buy : TransactionType.Sell, time, legs, fits ? TransactionStatus.Ok : TransactionStatus.NeedsReview,
                fits ? title : $"{title}: Betrag, Gebühr und Summe passen nicht zusammen, bitte prüfen");
        }

        decimal? Absolute(string[] names) => CsvTable.Amount(F(names), names[0]) is { } v ? Math.Abs(v) : null;

        Transaction Convert()
        {
            if (Converted().Match(notes) is not { Success: true } m || Name(m.Groups[1].Value) != coin || Name(m.Groups[3].Value) is var got && got == coin)
                return b.Review(time, kind, [Out(coin, amount)], $"Umtausch von {coin}: Der erhaltene Coin steht nicht lesbar in der Datei");
            return b.Build(TransactionType.Trade, time, [In(Name(m.Groups[3].Value), Read(m.Groups[2].Value)), Out(coin, amount)], note: $"Tausch {coin} in {Name(m.Groups[3].Value)}, Gebühr im Kurs enthalten");
        }

        static decimal Read(string text) => CsvTable.Amount(text, Notes[0]) is { } v and > 0 ? v : throw new ImportRowException($"Betrag '{text}' im Text ist nicht lesbar.");
    }

    /// <summary>Gestaktes Ether hieß bei Coinbase zeitweise ETH2.</summary>
    private static string Name(string text) => text.Trim().ToUpperInvariant() is var name && name == "ETH2" ? "ETH" : name;

    private static TransactionLeg Leg(ImportTxBuilder b, string coin, decimal amount, LegDirection direction, bool fee) =>
        Fiat.Is(coin) ? b.Leg(coin, AssetClass.Fiat, null, null, amount, direction, fee) : b.Leg(coin, amount, direction, fee);

    [GeneratedRegex(@"^(?:Bought|Sold) [\d.,]+ \w+ for ([\d.,]+) ([A-Z][A-Z0-9]*)\b")]
    private static partial Regex Traded();

    [GeneratedRegex(@"^Converted [\d.,]+ (\w+) to ([\d.,]+) (\w+)")]
    private static partial Regex Converted();
}
