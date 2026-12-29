using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Common;

namespace KryptoSteuer.Importers.Tests.Exchanges;

/// <summary>Erfundene Schlüssel für Coinbase, bei jedem Lauf neu.</summary>
internal static class CoinbaseKeys
{
    public static string New()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return key.ExportECPrivateKeyPem();
    }
}

/// <summary>Führt Einträge einer Börse durch den echten Import und beschreibt die Buchungen kurz.</summary>
internal sealed class BundleTest(EntryBundleImporter importer)
{
    public InMemoryImportStore Store { get; } = new();

    public async Task<ImportRunInfo> ImportAsync(IEnumerable<EntryGroup> groups)
    {
        var imports = new ImportService([importer], Store, TimeProvider.System);
        var bundle = importer.BuildBundle(DateTimeOffset.UnixEpoch, DateTimeOffset.UtcNow, groups);
        var run = await imports.PreviewAsync(new ImportInput("b.json", Encoding.UTF8.GetBytes(bundle)), Store.AccountId, null, CancellationToken.None);
        return await imports.CommitAsync(run.Id, CancellationToken.None);
    }

    /// <summary>Zum Beispiel „Buy +0.01 BTC -500 EUR fee-1.5 EUR“; Geprüftes trägt ein „?“, Ignoriertes ein „~“.</summary>
    public string[] Lines() => [.. Store.Transactions.OrderBy(t => t.TimestampUtc).ThenBy(t => t.ExternalId, StringComparer.Ordinal).Select(t =>
        (t.Status == TransactionStatus.NeedsReview ? "?" : t.Status == TransactionStatus.Ignored ? "~" : "") + t.Type
        + string.Concat(t.Legs.Select(l => $" {(l.IsFee ? "fee" : "")}{(l.Direction == LegDirection.In ? "+" : "-")}{l.Amount.ToString("0.############", System.Globalization.CultureInfo.InvariantCulture)} {Store.Assets.Single(a => a.Id == l.AssetId).Symbol}")))];

    public static JsonElement Json(string text) => JsonDocument.Parse(text).RootElement.Clone();
}
