using KryptoSteuer.Application.Securities;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Scalable;
using KryptoSteuer.Importers.TradeRepublic;

namespace KryptoSteuer.Importers.Common;

internal sealed class TradeRepublicSecurityRows : ISecurityRowReader
{
    public string Source => TradeRepublicCsvImporter.SourceName;
    public SecurityRow? Read(RawRecord record) => TradeRepublicCsvImporter.SecurityRowOf(record);
}

internal sealed class ScalableSecurityRows : ISecurityRowReader
{
    public string Source => ScalableCsvImporter.SourceName;
    public SecurityRow? Read(RawRecord record) => ScalableCsvImporter.SecurityRowOf(record);
}
