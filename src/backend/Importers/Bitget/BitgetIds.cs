namespace KryptoSteuer.Importers.Bitget;

/// <summary>
/// Dieselbe Buchung trägt im Export und in der API dieselbe Nummer. Die Mengen taugen nicht zum Abgleich, weil der Export mehr Nachkommastellen nennt.
/// </summary>
internal static class BitgetIds
{
    public const string FuturesCsv = "futures:";
    private static readonly (string Api, string Csv)[] Pairs = [(BitgetBundle.FuturesBills + ":", FuturesCsv), (BitgetBundle.SpotBills + ":", BitgetSpotCsv.IdPrefix)];

    /// <summary>Nummer im Export zu einer Nummer der API; <c>null</c>, wenn der Export diese Art nicht so nennt.</summary>
    public static string? InCsv(string apiId) => Swap(apiId, Pairs);

    public static string? InApi(string csvId) => Swap(csvId, Pairs.Select(p => (p.Csv, p.Api)));

    private static string? Swap(string id, IEnumerable<(string From, string To)> pairs) =>
        pairs.Where(p => id.StartsWith(p.From, StringComparison.Ordinal)).Select(p => p.To + id[p.From.Length..]).FirstOrDefault();
}
