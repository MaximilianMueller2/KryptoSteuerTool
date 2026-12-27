using KryptoSteuer.Application.Tax;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Importers.Bitget;

/// <summary>Anfangsbestände aus dem Bitget-Export der Spot-Buchungen: Die Spalte <c>Available</c> nennt den Bestand nach jeder Zeile.</summary>
public sealed class BitgetOpeningBalances : IOpeningBalanceReader
{
    public string Source => BitgetCsvImporter.SourceName;

    public string ExternalIdPrefix => BitgetSpotCsv.IdPrefix;

    public IReadOnlyList<CoinOpening> Read(IEnumerable<RawRecord> records) => BitgetSpotCsv.Openings(records);

    public IReadOnlyList<SourceRow> Rows(IEnumerable<RawRecord> records) => BitgetSpotCsv.SourceRows(records);
}
