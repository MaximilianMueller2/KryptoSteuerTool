using KryptoSteuer.Application.Imports;
using KryptoSteuer.Importers.Common;

namespace KryptoSteuer.Importers.Bitget;

/// <summary>
/// Übrige Dateien des Bitget-Sammelexports (ZIP mit über 40 CSV). Order-, Detail- und Positionslisten zeigen dieselben Trades wie die
/// "transactions"-Dateien und werden nicht gebraucht. Dateien mit eigenen Buchungen, deren Zeilen noch nie vorlagen, werden als Problem
/// gemeldet, damit nichts stillschweigend fehlt.
/// </summary>
internal static class BitgetExportFiles
{
    private enum Role { SpotView, FuturesView, Deposits, Unsupported }

    private static readonly (string Name, Role Role, string Columns)[] Known =
    [
        ("Spot-Orderverlauf", Role.SpotView, "Date,Type,Order Id,Trading pair,Base Asset,Quote Asset,Direction,Price,Order amount,Executed,Average Price,Trading volume,Status"),
        ("Spot-Orderdetails", Role.SpotView, "Date,Trading pair,Base Asset,Quote Asset,Direction,Price,Amount,Total,Fee,Fee Coin"),
        ("Futures-Orderverlauf", Role.FuturesView, "Date,Order ID,Direction,Coin,Futures,order source,Transaction type,Price,Average Price,Order amount,Executed,Trading volume,Realized P/L,NetProfits,Status"),
        ("Futures-Orderdetails", Role.FuturesView, "Date,Direction,Coin,Futures,Transaction amount,Average Price,Trading volume,Realized P/L,NetProfits,Fee"),
        ("Futures-Positionen", Role.FuturesView, "Futures,Opening time,Average entry price,Average closing price,Closed amount,Closed value,Position Pnl,Realized PnL,Fees,Opening fee,Closing fee,Closed time"),
        ("Ein- und Auszahlungen", Role.Deposits, "Date,Type,Funding account,Coin,Quantity,Address,TxID,Status"),
        ("Margin-Orderverlauf", Role.Unsupported, "Date,Type,Business,Order ID,Trading Pair,Base Asset,Quote Asset,Direction,Price,Order amount,Average Price,Executed,Trading volume,Status"),
        ("Margin-Transaktionen", Role.Unsupported, "Time,Pair,Coin,Type,Amount,fee,Balance"),
        ("Umtausch von Kleinstbeträgen", Role.Unsupported, "Duration,Conversion quantity,Conversion price,Fee (BGB),BGB received,Status"),
        ("Onchain-Orderverlauf", Role.Unsupported, "Coin,Chain,Direction,Order type,Order price($),Order time,Filled time,Amount paid,Amount received,Onchain order size,Realized Pnl,Filled price,Status,Transaction fee,Network fee"),
        ("Onchain-Transaktionen", Role.Unsupported, "Coin,Type,Time,Quantity,Balance"),
        ("Earn: Dual Investment", Role.Unsupported, "Time,Product Name,Strike Price,Amount,Type"),
        ("Earn: Shark Fin", Role.Unsupported, "Time,Product Name,Direction,APR,Duration,Amount,Type"),
        ("Earn: Simple Earn flexibel", Role.Unsupported, "Product name,Amount,Profit type,Date,Type,Status"),
        ("Earn: Simple Earn fest", Role.Unsupported, "Product name,Amount,Profit type,Duration,Date,Type"),
        ("Earn: On-chain Earn", Role.Unsupported, "Reference,Start time,Coin,Type,Interest coin,Amount,Handling fee,Status"),
        ("Earn: On-chain Earn, Erträge", Role.Unsupported, "Time,Coin,APR,Status,Reward coin,Interest"),
        ("Unified Account: Orderverlauf", Role.Unsupported, "Date,Order ID,Trade Type,Order Type,Delegate Type,Trading Pair,Base Asset,Quote Asset,Direction,Order Price,Order Quantity,Executed,Average Price,Trading Volume,Fee,Status,Entry Price,Reduce-only,Realized PnL,Realized ROI"),
        ("Unified Account: Positionen", Role.Unsupported, "Trading Pair,Trade Type,Direction,Margin Mode,Opening Time,Closed Time,Avg.Entry Price,Avg.Closing Price,Closed Amount,Closed Value,Position PnL,Funding Fee,Opening Fee,Closing Fee"),
        ("Unified Account: Transaktionen", Role.Unsupported, "Order ID,Date,Trade Type,Coin,Trading Pair,Transaction Type,Amount,Fee,Balance Changes,Balance"),
        ("Unified Account: Convert", Role.Unsupported, "Order ID,Date,Swap Type,Coin to Sell,Sell Quantity,Coin to Buy,Buy Quantity,Price"),
    ];

    public static ImportFileNote? Describe(ImportInput input, Func<CsvRow, bool> isFutures)
    {
        var rows = CsvReader.Read(input.Content).ToList();
        if (rows.Count == 0) return null;
        var header = string.Join(",", rows[0].Fields.Select(f => f.Trim()));
        var match = Known.FirstOrDefault(k => string.Equals(k.Columns, header, StringComparison.OrdinalIgnoreCase));
        if (match.Name is null) return null;

        var role = match.Role;
        // Einzahlungen auf das Spot-Konto stehen auch in den Spot-Transaktionen, solche auf andere Konten nicht unbedingt.
        if (role == Role.Deposits)
            role = rows.Skip(1).All(r => r.Fields.Count > 2 && string.Equals(r.Fields[2].Trim(), "Spot", StringComparison.OrdinalIgnoreCase))
                ? Role.SpotView : Role.Unsupported;

        if (role == Role.Unsupported)
            return new ImportFileNote(
                $"Bitget „{match.Name}“ mit {rows.Count - 1} {(rows.Count == 2 ? "Zeile" : "Zeilen")} kann die App noch nicht auswerten. Diese Buchungen fehlen im Datenbestand.",
                IsProblem: true);

        var (ledger, covers) = role == Role.SpotView
            ? ("Export spot transactions", (Func<CsvRow, bool>)BitgetSpotCsv.HasHeader)
            : ("Exported … Futures transactions", isFutures);
        return new ImportFileNote($"Nicht nötig: nur eine Übersicht, die Buchungen stehen in „{ledger}“.", IsProblem: false,
            CoveredBy: other => CsvReader.Read(other.Content).Take(2).ToList() is [var first, _] && covers(first),
            MissingReason: $"Bitget „{match.Name}“ ist nur eine Übersicht. Lade die Datei „{ledger}“ aus demselben Export mit hoch, sie enthält die Buchungen.");
    }
}
