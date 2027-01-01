using System.Globalization;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Application.Tax;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Common;

namespace KryptoSteuer.Importers.Bitget;

/// <summary>
/// Bitget-Export "Export spot transactions": <c>order, Date, Coin, Type, Amount, Fee, Available</c>, eine Zeile je Coin-Bewegung.
/// Ein Trade besteht aus zwei Zeilen (Zugang und Abgang), die hier zu einer Buchung zusammengeführt werden. Was sich nicht sicher
/// zuordnen lässt, geht einzeln in die Prüfung. Der Bestand ändert sich je Zeile um <c>Amount + Fee</c>.
/// </summary>
internal static class BitgetSpotCsv
{
    /// <summary>Anfang der externen ID aller Buchungen dieses Exports.</summary>
    public const string IdPrefix = "spot:";

    private static readonly string[] Columns = ["order", "Date", "Coin", "Type", "Amount", "Fee", "Available"];

    /// <summary>Reihenfolge, in der ein Coin als Quote (Preiswährung) gilt; bestimmt, ob ein Trade Kauf oder Verkauf ist.</summary>
    private static readonly string[] Quotes = ["EUR", "USD", "GBP", "CHF", "USDT", "USDC", "BTC", "ETH", "BGB"];
    private static readonly HashSet<string> Fiat = new(StringComparer.OrdinalIgnoreCase) { "EUR", "USD", "GBP", "CHF" };
    private static readonly HashSet<string> UsdStablecoins = new(StringComparer.OrdinalIgnoreCase) { "USDT", "USDC" };

    private static readonly TimeSpan SameTrade = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan SameConversion = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan SamePurchase = TimeSpan.FromMinutes(30);

    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    private sealed record Row(CsvRow Csv, string Id, DateTime Local, string Coin, string Type, decimal Amount, decimal Fee, decimal? Available);

    public static bool HasHeader(CsvRow header) =>
        header.Fields.Count == Columns.Length && header.Fields.Zip(Columns).All(p => string.Equals(p.First.Trim(), p.Second, StringComparison.OrdinalIgnoreCase));

    // ---- Parse -------------------------------------------------------------------------------------------

    /// <param name="resolveOffset">Bestimmt die Zeitzone aus Nummer und Ortszeit der Zeilen; <c>null</c> bricht den Import ab (Fehler ist gemeldet).</param>
    public static IEnumerable<RawRecord> Parse(
        string source, List<CsvRow> all, ImportContext context, Func<IReadOnlyCollection<(string Id, DateTime Local)>, TimeSpan?> resolveOffset)
    {
        var header = all[0];
        var rows = new List<Row>();
        foreach (var csv in all.Skip(1))
        {
            context.RowsRead++;
            try
            {
                rows.Add(Read(csv));
            }
            catch (ImportRowException ex)
            {
                context.AddError(csv.LineNumber, ex.Message);
            }
        }

        if (rows.Count == 0 || resolveOffset(rows.Select(r => (r.Id, r.Local)).ToList()) is null)
            yield break;

        // Die Nummern steigen mit der Zeit; innerhalb einer Sekunde sind sie die einzige verlässliche Reihenfolge.
        rows = rows.OrderBy(r => r.Local).ThenBy(r => r.Id.Length).ThenBy(r => r.Id, StringComparer.Ordinal).ToList();
        CheckBalances(rows, context);

        foreach (var group in Pair(rows, context).OrderBy(g => g[0].Local))
        {
            var payload = string.Join("\n", group.Select(r => r.Csv.RawText).Prepend(header.RawText));
            yield return new RawRecord
            {
                Source = source,
                ExternalId = IdPrefix + group[0].Id,
                Payload = payload,
                FileHash = context.FileHash,
                ContentHash = IdempotencyKey.Sha256Hex(payload),
                LineNumber = group.Min(r => r.Csv.LineNumber),
                ImportRunId = context.ImportRunId,
                ImportedAtUtc = context.ImportedAtUtc,
            };
        }
    }

    private static List<Row[]> Pair(List<Row> rows, ImportContext context)
    {
        var result = new List<Row[]>();
        var paired = new HashSet<Row>();

        void Add(params Row[] group)
        {
            result.Add(group);
            paired.UnionWith(group);
        }

        PairTrades(rows.Where(IsTrade).ToList(), Add);

        // Euro-Umtausch: erst die Belastung, Sekunden später die Gutschrift. Token-Umstellung: beide Zeilen gleichzeitig.
        PairNeighbours(rows.Where(r => Is(r, "Fiat")).ToList(), SameConversion, outFirst: true, Add);
        PairNeighbours(rows.Where(IsMigration).ToList(), SameConversion, outFirst: false, Add);

        foreach (var debit in rows.Where(r => IsBalancePurchase(r) && r.Amount < 0 && Fiat.Contains(r.Coin)))
        {
            // Nur mit der nächsten Stablecoin-Gutschrift und nur bei plausiblem Kurs; sonst bleiben beide Zeilen einzeln.
            var credit = rows.FirstOrDefault(r => !paired.Contains(r) && r.Local >= debit.Local && r.Local - debit.Local <= SamePurchase
                && Is(r, "Deposit") && r.Amount > 0 && UsdStablecoins.Contains(r.Coin));
            if (credit is null || -debit.Amount / credit.Amount is < 0.6m or > 1.2m) continue;
            Add(debit, credit);
            context.AddWarning(
                $"Kauf über Bitget-Guthaben am {debit.Local.ToString("dd.MM.yyyy", German)}: Die Belastung von {Number(-debit.Amount)} {debit.Coin} und die " +
                $"Gutschrift von {Number(credit.Amount)} {credit.Coin} kurz danach wurden als ein Kauf gebucht. Bitte kurz prüfen, ob das stimmt.");
        }

        foreach (var migration in result.Where(g => IsMigration(g[0])))
        {
            var (from, to) = migration[0].Amount < 0 ? (migration[0], migration[1]) : (migration[1], migration[0]);
            context.AddWarning(
                $"Token-Umstellung am {from.Local.ToString("dd.MM.yyyy", German)}: {Number(-from.Amount)} {from.Coin} wurden zu {Number(to.Amount)} {to.Coin}. " +
                "Sie ist wie Wrapping als Tausch gebucht (Veräußerung und Neuanschaffung); steuerlich ist das nicht abschließend geklärt.");
        }

        result.AddRange(rows.Where(r => !paired.Contains(r)).Select(r => new[] { r }));
        return result;
    }

    private static void PairTrades(List<Row> trades, Action<Row[]> add)
    {
        for (var start = 0; start < trades.Count;)
        {
            var end = start + 1;
            while (end < trades.Count && trades[end].Local - trades[end - 1].Local <= SameTrade) end++;
            var group = trades[start..end];
            start = end;

            // Üblich: je Ausführung zwei aufeinanderfolgende Zeilen.
            var alternating = group.Count % 2 == 0 && Enumerable.Range(0, group.Count / 2).All(i => Opposite(group[2 * i], group[2 * i + 1]));
            if (alternating)
            {
                for (var i = 0; i < group.Count; i += 2) add([group[i], group[i + 1]]);
                continue;
            }

            // Sonst bei genau zwei Coins: k-ter Zugang gehört zum k-ten Abgang.
            var ins = group.Where(r => r.Amount > 0).ToList();
            var outs = group.Where(r => r.Amount < 0).ToList();
            if (ins.Count > 0 && outs.Count > 0 && ins.Select(r => r.Coin).Distinct().Count() == 1 && outs.Select(r => r.Coin).Distinct().Count() == 1
                && !string.Equals(ins[0].Coin, outs[0].Coin, StringComparison.OrdinalIgnoreCase))
            {
                // Verschieden viele Zeilen (Teilausführungen zusammengefasst): zusammen sind sie ein Trade.
                if (ins.Count != outs.Count) add([.. group]);
                else
                    for (var i = 0; i < ins.Count; i++)
                        add(string.CompareOrdinal(ins[i].Id, outs[i].Id) < 0 ? [ins[i], outs[i]] : [outs[i], ins[i]]);
            }
        }
    }

    private static void PairNeighbours(List<Row> rows, TimeSpan window, bool outFirst, Action<Row[]> add)
    {
        for (var i = 0; i + 1 < rows.Count; i++)
        {
            var (a, b) = (rows[i], rows[i + 1]);
            if (!Opposite(a, b) || b.Local - a.Local > window || (outFirst && a.Amount > 0)) continue;
            add([a, b]);
            i++;
        }
    }

    /// <summary>Bestand je Coin fortschreiben: Anfangsbestand (frühere Käufe fehlen) und fehlende Zeilen erkennen.</summary>
    private static void CheckBalances(List<Row> rows, ImportContext context)
    {
        var opening = new List<string>();
        var gaps = new List<string>();
        foreach (var coin in rows.Where(r => r.Available is not null).GroupBy(r => r.Coin, StringComparer.OrdinalIgnoreCase))
        {
            decimal? balance = null;
            foreach (var r in coin)
            {
                var (before, tolerance) = Before(r);
                if (balance is null)
                {
                    if (before > tolerance) opening.Add($"{Number(before)} {coin.Key}");
                }
                else if (Math.Abs(balance.Value - before) > tolerance)
                    gaps.Add($"{coin.Key} am {r.Local.ToString("dd.MM.yyyy HH:mm", German)}");

                balance = r.Available;
            }
        }

        context.HistoryMissing = opening.Count > 0;
        if (opening.Count > 0)
            context.AddWarning(
                $"Zu Beginn der Datei ({rows[0].Local.ToString("dd.MM.yyyy", German)}) lagen schon {string.Join(", ", opening)} auf dem Konto. Wann und zu welchem " +
                "Preis du sie gekauft hast, steht nicht in dieser Datei. Lade dafür einen älteren Export hoch (Bitget exportiert je Datei nur einen begrenzten Zeitraum).");
        if (gaps.Count > 0)
            context.AddWarning($"Bestand nicht lückenlos an {gaps.Count} Stellen, es fehlen vermutlich Zeilen im Export: " +
                               string.Join("; ", gaps.Take(5)) + (gaps.Count > 5 ? "; …" : "."));
    }

    /// <summary>Bestand unmittelbar vor der Zeile und die Abweichung, ab der er als Bestand gilt (Rundung im Export).</summary>
    private static (decimal Before, decimal Tolerance) Before(Row r) =>
        (r.Available!.Value - r.Amount - r.Fee, 0.000001m * Math.Max(1m, Math.Abs(r.Available.Value)));

    /// <summary>
    /// Bestände ohne Zugang in den Daten, je Coin über alle Dateien eines Kontos: vor der ersten Zeile, zwischen zwei Zeilen oder aus einem anderen Bereich von
    /// Bitget. Was vorher auf demselben Weg verschwand (z. B. in Earn angelegt), wird gegengerechnet. Lag der Coin auch in Futures, zählen beide Kontostände
    /// zusammen (<see cref="BitgetAreas"/>). Die Nummern steigen mit der Zeit und hängen nicht von der Zeitzone ab.
    /// </summary>
    public static IReadOnlyList<CoinOpening> Openings(IReadOnlyCollection<RawRecord> records, IReadOnlyList<BitgetStep> futures, IReadOnlyList<BitgetStep> known, decimal rounding)
    {
        var inFutures = futures.ToLookup(s => s.Coin, StringComparer.OrdinalIgnoreCase);
        var elsewhere = known.ToLookup(s => s.Coin, StringComparer.OrdinalIgnoreCase);
        var spot = InOrder(records).Where(x => x.Row.Available is not null).ToLookup(x => x.Row.Coin, StringComparer.OrdinalIgnoreCase);
        return
        [
            .. spot.Where(coin => !inFutures.Contains(coin.Key)).SelectMany(coin => Unexplained(coin.Key, [.. coin])),
            .. inFutures.SelectMany(coin => BitgetAreas.Walk(coin.Key, [.. spot[coin.Key].Select(StepOf), .. coin, .. elsewhere[coin.Key]], UsdStablecoins.Contains(coin.Key), rounding)),
        ];
    }

    private static BitgetStep StepOf((RawRecord Raw, Row Row) x) =>
        new(x.Raw.Id, x.Row.Id, x.Row.Coin, Futures: false, Before(x.Row).Before, x.Row.Available!.Value,
            Is(x.Row, "Transfer out") ? -Math.Abs(x.Row.Amount) : Is(x.Row, "Transfer in") ? Math.Abs(x.Row.Amount) : 0m);

    public static IReadOnlyList<SourceRow> SourceRows(IEnumerable<RawRecord> records) =>
        InOrder(records).Select(x => new SourceRow(x.Raw.Id, x.Row.Coin, x.Row.Type, x.Row.Amount + x.Row.Fee, x.Row.Available)).ToList();

    private static IEnumerable<(RawRecord Raw, Row Row)> InOrder(IEnumerable<RawRecord> records) =>
        records.Where(raw => raw.ExternalId!.StartsWith(IdPrefix, StringComparison.Ordinal)).SelectMany(raw => CsvReader.Read(System.Text.Encoding.UTF8.GetBytes(raw.Payload)).Skip(1).Select(csv => (Raw: raw, Row: Read(csv))))
            .DistinctBy(x => (x.Row.Id, x.Row.Coin)).OrderBy(x => x.Row.Id.Length).ThenBy(x => x.Row.Id, StringComparer.Ordinal);

    private static IEnumerable<CoinOpening> Unexplained(string coin, List<(RawRecord Raw, Row Row)> rows)
    {
        // Menge, die ohne Verkauf verschwunden ist und deshalb ohne Kauf zurückkommen darf.
        var away = 0m;
        decimal Unknown(decimal arrived)
        {
            var back = Math.Min(away, arrived);
            away -= back;
            return arrived - back;
        }

        for (var i = 0; i < rows.Count; i++)
        {
            var (raw, row) = rows[i];
            var previous = i == 0 ? (Guid?)null : rows[i - 1].Raw.Id;
            var (before, tolerance) = Before(row);
            var jump = before - (i == 0 ? 0m : rows[i - 1].Row.Available!.Value);
            if (jump < -tolerance) away -= jump;
            else if (jump > tolerance && Unknown(jump) is var gap && gap > tolerance)
                yield return new CoinOpening(raw.Id, coin, gap, i == 0 ? OpeningOrigin.BeforeExport : OpeningOrigin.MissingRows, previous);

            if (Is(row, "Transfer out")) away += Math.Abs(row.Amount);
            else if (Is(row, "Transfer in") && Unknown(Math.Abs(row.Amount)) is var arrived && arrived > tolerance)
                yield return new CoinOpening(raw.Id, coin, arrived, OpeningOrigin.OtherArea, previous);
        }
    }

    // ---- Normalize ---------------------------------------------------------------------------------------

    public static Transaction Normalize(IReadOnlyList<CsvRow> payload, RawRecord record, ImportContext context, TimeSpan offset)
    {
        var rows = payload.Skip(1).Select(Read).ToList();
        var b = new ImportTxBuilder(record, context);
        var time = new DateTimeOffset(rows[0].Local, offset).ToUniversalTime();
        return rows.Count > 1 ? Exchange(b, rows, time) : Single(b, rows[0], time);
    }

    private static Transaction Exchange(ImportTxBuilder b, List<Row> rows, DateTimeOffset time)
    {
        var received = Total(rows.Where(r => r.Amount > 0));
        var given = Total(rows.Where(r => r.Amount < 0));
        var legs = new List<TransactionLeg>
        {
            b.Leg(received.Coin, received.Amount, LegDirection.In),
            b.Leg(given.Coin, -given.Amount, LegDirection.Out),
        };
        var fees = new[] { received, given }.Where(r => r.Fee != 0).ToList();
        if (fees.Count > 1) throw new ImportRowException("Gebühren in zwei Coins in einem Trade werden nicht unterstützt.");
        if (fees.Count == 1) legs.Add(FeeLeg(b, fees[0]));

        if (IsMigration(received))
            return b.Build(TransactionType.Trade, time, legs,
                note: $"Token-Umstellung {given.Coin} → {received.Coin} durch Bitget, wie Wrapping als Tausch behandelt");

        var (rankIn, rankOut) = (QuoteRank(received.Coin), QuoteRank(given.Coin));
        var type = rankIn == rankOut ? TransactionType.Trade : rankOut < rankIn ? TransactionType.Buy : TransactionType.Sell;
        var note = IsBalancePurchase(given) ? "Kauf über Bitget-Guthaben (Belastung und Gutschrift zusammengeführt)"
            : Is(given, "Fiat") ? "Umtausch über Bitget (Fiat)" : null;
        return b.Build(type, time, legs, note: note);
    }

    /// <summary>Zeilen desselben Coins zu einer Summe.</summary>
    private static Row Total(IEnumerable<Row> rows) => rows.Aggregate((a, b) => a with { Amount = a.Amount + b.Amount, Fee = a.Fee + b.Fee });

    private static Transaction Single(ImportTxBuilder b, Row r, DateTimeOffset time)
    {
        var t = r.Type.ToLowerInvariant();
        TransactionLeg Main() => b.Leg(r.Coin, Math.Abs(r.Amount), r.Amount < 0 ? LegDirection.Out : LegDirection.In);
        List<TransactionLeg> All()
        {
            var legs = new List<TransactionLeg>();
            if (r.Amount != 0) legs.Add(Main());
            if (r.Fee != 0) legs.Add(FeeLeg(b, r));
            return legs;
        }

        if (t is "transfer out" or "transfer in")
            return b.Ignored(time, r.Type, "interner Transfer zwischen Bitget-Konten (Spot, Futures)");
        if (t is "deposit" or "deposit credited" && r.Amount > 0)
            return b.Build(TransactionType.Deposit, time, All());
        if (t is "withdraw" or "withdrawal" && r.Amount < 0)
            return b.Build(TransactionType.Withdrawal, time, All());
        if (t.StartsWith("airdrop reward", StringComparison.Ordinal) && r.Amount > 0)
            return b.Build(TransactionType.Airdrop, time, All(), note: r.Type);
        if (t.StartsWith("rebate reward", StringComparison.Ordinal) && r.Amount > 0)
            return b.Build(TransactionType.Bonus, time, All(), note: r.Type);
        if (IsTrade(r) || Is(r, "Fiat") || IsMigration(r) || IsBalancePurchase(r))
            return b.Build(TransactionType.Unknown, time, All(), TransactionStatus.NeedsReview,
                $"'{r.Type}' {r.Coin}: Die Gegenbuchung fehlt in der Datei oder ist nicht eindeutig");
        return b.Review(time, r.Type.Length > 0 ? r.Type : "spot", All());
    }

    // ---- Hilfen ------------------------------------------------------------------------------------------

    private static bool Is(Row r, string type) => string.Equals(r.Type, type, StringComparison.OrdinalIgnoreCase);

    private static bool IsTrade(Row r) => Is(r, "Buy") || Is(r, "Sell");

    private static bool IsMigration(Row r) => Is(r, "Reduce exchange rate") || Is(r, "Increase exchange rate");

    private static bool IsBalancePurchase(Row r) => Is(r, "Deduction from balance to buy/sell");

    private static bool Opposite(Row a, Row b) => a.Amount * b.Amount < 0 && !string.Equals(a.Coin, b.Coin, StringComparison.OrdinalIgnoreCase);

    private static int QuoteRank(string coin)
    {
        var index = Array.FindIndex(Quotes, q => string.Equals(q, coin, StringComparison.OrdinalIgnoreCase));
        return index < 0 ? int.MaxValue : index;
    }

    private static TransactionLeg FeeLeg(ImportTxBuilder b, Row r) => r.Fee < 0
        ? b.Leg(r.Coin, -r.Fee, LegDirection.Out, isFee: true)
        : throw new ImportRowException($"Positive Gebühr '{r.Fee.ToString(CultureInfo.InvariantCulture)}' ist nicht vorgesehen.");

    private static string Number(decimal value) => value.ToString("0.########", German);

    private static Row Read(CsvRow csv)
    {
        if (csv.Fields.Count != Columns.Length)
            throw new ImportRowException($"{csv.Fields.Count} Spalten statt {Columns.Length}.");
        var f = csv.Fields.Select(x => x.Trim()).ToArray();
        if (f[0].Length == 0) throw new ImportRowException("Order-Nummer fehlt.");
        if (f[2].Length == 0) throw new ImportRowException("Spalte Coin ist leer.");
        if (!DateTime.TryParseExact(f[1], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
            throw new ImportRowException($"Ungültiges Datum '{f[1]}' (erwartet yyyy-MM-dd HH:mm:ss).");
        return new Row(csv, f[0], local, f[2], f[3],
            Dec(f[4]) ?? throw new ImportRowException($"Ungültiger Betrag '{f[4]}'."),
            Dec(f[5]) ?? throw new ImportRowException($"Ungültige Gebühr '{f[5]}'."), Dec(f[6]));
    }

    private static decimal? Dec(string text) =>
        decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;
}
