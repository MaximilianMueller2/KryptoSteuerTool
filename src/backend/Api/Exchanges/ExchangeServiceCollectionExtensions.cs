using KryptoSteuer.Api.Prices;
using KryptoSteuer.Application.Prices;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Importers.Banking;
using KryptoSteuer.Importers.Bitget;
using KryptoSteuer.Importers.Bitvavo;
using KryptoSteuer.Importers.Bybit;
using KryptoSteuer.Importers.Scalable;

namespace KryptoSteuer.Api.Exchanges;

public static class ExchangeServiceCollectionExtensions
{
    /// <summary>Angebundene Börsen: HTTP-Clients, Abruf-Dienste und automatischer Abruf (abschaltbar). Neue Börse: hier ergänzen.</summary>
    public static IServiceCollection AddExchanges(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpClient(BitgetClientFactory.HttpClientName, client =>
        {
            client.BaseAddress = new Uri("https://api.bitget.com");
            client.Timeout = TimeSpan.FromSeconds(30);
        });
        services.AddSingleton<IBitgetClientFactory, BitgetClientFactory>();
        services.AddScoped<BitgetSyncService>();
        services.AddScoped<IExchangeConnector>(sp => sp.GetRequiredService<BitgetSyncService>());

        services.AddHttpClient(BitvavoClientFactory.HttpClientName, client =>
        {
            client.BaseAddress = new Uri("https://api.bitvavo.com");
            client.Timeout = TimeSpan.FromSeconds(30);
        });
        services.AddSingleton<IBitvavoClientFactory, BitvavoClientFactory>();
        services.AddScoped<BitvavoSyncService>();
        services.AddScoped<IExchangeConnector>(sp => sp.GetRequiredService<BitvavoSyncService>());

        services.AddHttpClient(BybitClientFactory.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(30));
        services.AddSingleton<IBybitClientFactory, BybitClientFactory>();
        services.AddScoped<BybitSyncService>();
        services.AddScoped<IExchangeConnector>(sp => sp.GetRequiredService<BybitSyncService>());

        services.AddHttpClient(BankClientFactory.HttpClientName, client =>
        {
            client.BaseAddress = new Uri("https://api.enablebanking.com");
            client.Timeout = TimeSpan.FromSeconds(60);
        });
        services.AddSingleton<IBankClientFactory, BankClientFactory>();
        services.AddScoped<BankSyncService>();
        services.AddScoped<IExchangeConnector>(sp => sp.GetRequiredService<BankSyncService>());

        services.AddScoped<ScalableSyncService>();
        services.AddScoped<IExchangeConnector>(sp => sp.GetRequiredService<ScalableSyncService>());

        services.AddLiveFeeds();
        services.AddSingleton<CoinGeckoPrices>();
        services.AddSingleton<Wealth.CoinHistory>();
        services.AddSingleton<ILivePriceSource, ExchangeLivePrices>();
        services.AddSingleton<ExchangeHub>();
        services.AddSingleton<Wealth.DailyPriceState>();
        services.AddScoped<Wealth.DailyCoinPrices>();
        services.AddScoped<Wealth.MetalPrices>();
        services.AddScoped<Wealth.WealthService>();

        // EZB-Referenzkurse für die Umrechnung von USD-Stablecoins
        services.AddHttpClient(EcbRatesClient.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(60));
        services.AddScoped(sp => new EcbRatesClient(sp.GetRequiredService<IHttpClientFactory>().CreateClient(EcbRatesClient.HttpClientName), configuration));

        services.AddScoped<IEcbRateSource>(sp => sp.GetRequiredService<EcbRatesClient>());

        // Kurshistorie der Börsen für fehlende Kurse (öffentlich, ohne Anmeldung)
        services.AddMarketPrices();

        services.AddHostedService(sp => ActivatorUtilities.CreateInstance<ExchangeRefreshService>(sp));

        return services;
    }

    /// <summary>Automatischer Abruf; <c>Bitget:DailySync:Enabled=false</c> aus früheren Versionen gilt weiter.</summary>
    public static bool AutoRefreshEnabled(IConfiguration configuration) =>
        configuration.GetValue("Exchanges:AutoRefresh:Enabled", true) && configuration.GetValue("Bitget:DailySync:Enabled", true);
}
