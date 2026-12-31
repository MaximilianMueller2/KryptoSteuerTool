using KryptoSteuer.Application.Tax;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Importers.Bitget;

/// <summary>Anfangsbestände aus den Bitget-Exporten: Die Spalten <c>Available</c> (Spot) und <c>Wallet balance</c> (Futures) nennen den Bestand nach jeder Zeile.</summary>
public sealed class BitgetOpeningBalances : IOpeningBalanceReader
{
    public string Source => BitgetCsvImporter.SourceName;

    public string ExternalIdPrefix => "";

    public IReadOnlyList<CoinOpening> Read(IEnumerable<RawRecord> records)
    {
        var all = records.ToList();
        return BitgetSpotCsv.Openings(all, BitgetCsvImporter.FuturesSteps(all));
    }

    public IReadOnlyList<SourceRow> Rows(IEnumerable<RawRecord> records) => BitgetSpotCsv.SourceRows(records);
}
