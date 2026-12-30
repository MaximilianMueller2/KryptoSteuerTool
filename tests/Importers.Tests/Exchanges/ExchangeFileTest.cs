using System.Text;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Importers.Common;

namespace KryptoSteuer.Importers.Tests.Exchanges;

/// <summary>Lädt erfundene Dateien und Abrufe derselben Börse in ein Konto und beschreibt die Buchungen kurz wie <see cref="BundleTest"/>.</summary>
internal sealed class ExchangeFileTest(IImporter file, EntryBundleImporter api)
{
    private readonly BundleTest _test = new(api);

    public InMemoryImportStore Store => _test.Store;
    public string[] Lines() => _test.Lines();
    public Task<ImportRunInfo> ApiAsync(IEnumerable<EntryGroup> groups) => _test.ImportAsync(groups);

    public async Task<ImportRunInfo> FileAsync(params string[] lines)
    {
        var imports = new ImportService([file], Store, TimeProvider.System);
        var run = await imports.PreviewAsync(new ImportInput("export.csv", Encoding.UTF8.GetBytes(string.Join('\n', lines))), Store.AccountId, null, CancellationToken.None);
        return await imports.CommitAsync(run.Id, CancellationToken.None);
    }
}
