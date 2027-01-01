using KryptoSteuer.Application.Accounts;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Health;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Application.Prices;
using KryptoSteuer.Application.Reports;
using KryptoSteuer.Application.Tax;
using KryptoSteuer.Application.Secrets;
using KryptoSteuer.Infrastructure.Secrets;
using KryptoSteuer.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace KryptoSteuer.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "Postgres";
    public const string DataProtectionKeysPathKey = "DataProtection:KeysPath";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        // Der Connection-String wird erst beim ersten Zugriff gelesen. So greifen auch
        // Konfigurationsüberschreibungen, die später hinzukommen (z. B. in Integrationstests).
        services.AddDbContext<AppDbContext>((serviceProvider, options) =>
        {
            var configuration = serviceProvider.GetRequiredService<IConfiguration>();
            var connectionString = configuration.GetConnectionString(ConnectionStringName)
                ?? throw new InvalidOperationException(
                    $"ConnectionStrings:{ConnectionStringName} ist nicht konfiguriert.");
            options.UseNpgsql(connectionString);
        });

        services.AddScoped<IDatabaseProbe, NpgsqlDatabaseProbe>();
        services.AddScoped<EfImportStore>();
        services.AddScoped<IImportStore>(sp => sp.GetRequiredService<EfImportStore>());
        services.AddScoped<IAccountRepository>(sp => sp.GetRequiredService<EfImportStore>());

        // Schlüsselring außerhalb der Datenbank; ohne Pfad gilt der Standardort des Betriebssystems
        // (lokal: Benutzerprofil, im Container: Volume über DataProtection__KeysPath).
        services.AddDataProtection().SetApplicationName("KryptoSteuer");
        services.AddOptions<KeyManagementOptions>().Configure<IConfiguration, ILoggerFactory>(
            (options, configuration, loggerFactory) =>
            {
                var keysPath = configuration[DataProtectionKeysPathKey];
                if (!string.IsNullOrWhiteSpace(keysPath))
                    options.XmlRepository = new FileSystemXmlRepository(new DirectoryInfo(keysPath), loggerFactory);
            });
        services.AddSingleton<ISecretProtector, DataProtectionSecretProtector>();

        services.AddScoped<IExchangeSyncStore, EfExchangeSyncStore>();
        services.AddScoped<IConnectionStore, EfConnectionStore>();
        services.AddScoped<Application.Privacy.IPersonalDataStore, EfPersonalDataStore>();
        services.AddSingleton<BankMoveBundle>();
        services.AddScoped<Application.Banking.IBankMoveStore, EfBankMoveStore>();
        services.AddScoped<Application.Banking.IBankFetchStore, EfBankFetchStore>();
        services.AddScoped<KryptoSteuer.Application.Ledger.ILedgerStore, EfLedgerStore>();
        services.AddScoped<KryptoSteuer.Application.TaxReturns.ITaxReturnStore, EfTaxReturnStore>();
        services.AddScoped<KryptoSteuer.Application.TaxReturns.Wages.IWageDocumentStore, EfWageDocumentStore>();
        services.AddScoped<KryptoSteuer.Application.TaxReturns.IReceiptStore, EfReceiptStore>();
        services.AddScoped<EfTaxStore>();
        services.AddScoped<ITaxDataStore>(sp => sp.GetRequiredService<EfTaxStore>());
        services.AddScoped<IPriceStore>(sp => sp.GetRequiredService<EfTaxStore>());
        services.AddScoped<IReviewStore>(sp => sp.GetRequiredService<EfTaxStore>());
        services.AddScoped<KryptoSteuer.Application.Securities.ISecurityDecisionStore>(sp => sp.GetRequiredService<EfTaxStore>());
        services.AddScoped<IReportStore>(sp => sp.GetRequiredService<EfTaxStore>());
        services.AddSingleton<SeriesCache>();
        services.AddSingleton<QuoteCache>();
        services.AddSingleton<FundReportCache>();
        services.AddScoped<KryptoSteuer.Application.Bitcoin.IMarketSeriesStore, EfMarketSeriesStore>();
        services.AddScoped<KryptoSteuer.Application.Assets.IFundReportStore, EfFundReportStore>();
        services.AddScoped<KryptoSteuer.Application.Bitcoin.ICalculationStore, EfCalculationStore>();
        services.AddScoped<KryptoSteuer.Application.Market.ISourceCheckStore, EfSourceCheckStore>();
        services.AddScoped<KryptoSteuer.Application.Equities.IEquityStore, EfEquityStore>();
        services.AddScoped<KryptoSteuer.Application.Wealth.IWealthStore, EfWealthStore>();
        services.AddScoped<KryptoSteuer.Application.Finance.IFinanceStore, EfFinanceStore>();
        services.AddScoped<KryptoSteuer.Application.Ai.IAiStore, EfAiStore>();
        services.AddScoped<KryptoSteuer.Application.Risk.IRiskStore, EfRiskStore>();
        services.AddScoped<KryptoSteuer.Application.Secrets.IServiceKeyStore, EfServiceKeyStore>();
        services.AddScoped<KryptoSteuer.Application.Social.ISocialStore, EfSocialStore>();
        return services;
    }
}
