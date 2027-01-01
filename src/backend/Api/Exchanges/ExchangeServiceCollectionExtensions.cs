using KryptoSteuer.Api.Prices;
using KryptoSteuer.Application.Prices;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Importers.Banking;
using KryptoSteuer.Importers.Bitget;
using KryptoSteuer.Importers.Bitvavo;
using KryptoSteuer.Importers.Bybit;
using KryptoSteuer.Importers.Coinbase;
using KryptoSteuer.Importers.Kraken;
using KryptoSteuer.Importers.Scalable;
using KryptoSteuer.Importers.Wallets;

namespace KryptoSteuer.Api.Exchanges;

public static class ExchangeServiceCollectionExtensions
{
    public const string WalletClientName = "wallet";

    /// <summary>Angebundene Börsen: HTTP-Clients, Abruf-Dienste und automatischer Abruf (abschaltbar). Neue Börse: hier ergänzen.</summary>
    public static IServiceCollection AddExchanges(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpClient(BitgetClientFactory.HttpClientName, client =>
        {
            client.BaseAddress = new Uri("https://api.bitget.com");
            client.Timeout = TimeSpan.FromSeconds(30);
        });
        services.AddSingleton<IBitgetClientFactory, BitgetClientFactory>();
        services.AddConnector<BitgetSyncService>();

        services.AddHttpClient(BitvavoClientFactory.HttpClientName, client =>
        {
            client.BaseAddress = new Uri("https://api.bitvavo.com");
            client.Timeout = TimeSpan.FromSeconds(30);
        });
        services.AddSingleton<IBitvavoClientFactory, BitvavoClientFactory>();
        services.AddConnector<BitvavoSyncService>();

        services.AddHttpClient(BybitClientFactory.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(30));
        services.AddSingleton<IBybitClientFactory, BybitClientFactory>();
        services.AddConnector<BybitSyncService>();

        services.AddHttpClient(KrakenClientFactory.HttpClientName, client =>
        {
            client.BaseAddress = new Uri("https://api.kraken.com");
            client.Timeout = TimeSpan.FromSeconds(30);
        });
        services.AddSingleton<IKrakenClientFactory, KrakenClientFactory>();
        services.AddConnector<KrakenSyncService>();

        services.AddHttpClient(KrakenFuturesClientFactory.HttpClientName, client =>
        {
            client.BaseAddress = new Uri("https://futures.kraken.com");
            client.Timeout = TimeSpan.FromSeconds(30);
        });
        services.AddSingleton<IKrakenFuturesClientFactory, KrakenFuturesClientFactory>();
        services.AddConnector<KrakenFuturesSyncService>();

        services.AddHttpClient(CoinbaseClientFactory.HttpClientName, client =>
        {
            client.BaseAddress = new Uri("https://api.coinbase.com");
            client.Timeout = TimeSpan.FromSeconds(30);
        });
        services.AddSingleton<ICoinbaseClientFactory, CoinbaseClientFactory>();
        services.AddConnector<CoinbaseSyncService>();

        services.AddHttpClient(BankClientFactory.HttpClientName, client =>
        {
            client.BaseAddress = new Uri("https://api.enablebanking.com");
            client.Timeout = TimeSpan.FromSeconds(60);
        });
        services.AddSingleton<IBankClientFactory, BankClientFactory>();
        // Setzt docker-compose.yml: Dort führt der Dienst „zurueck“ von https://localhost in die App.
        services.AddSingleton(new BankReturnPage(!string.IsNullOrEmpty(configuration["Banking:ReturnCertificatePath"])));
        services.AddConnector<BankSyncService>();

        services.AddConnector<ScalableSyncService>();

        services.AddHttpClient(WalletClientName, client => client.Timeout = TimeSpan.FromSeconds(20));
        services.AddScoped(sp => new WalletReader(sp.GetRequiredService<IHttpClientFactory>().CreateClient(WalletClientName), sp.GetRequiredService<TimeProvider>())
        {
            Pause = configuration.GetValue("Wallets:Pause", TimeSpan.FromMilliseconds(120)),
        });
        services.AddConnector<WalletSyncService>();

        services.AddLiveFeeds();
        services.AddSingleton<CoinGeckoPrices>();
        services.AddSingleton<Wealth.CoinHistory>();
        services.AddSingleton<ILivePriceSource, ExchangeLivePrices>();
        services.AddSingleton<ExchangeHub>();
        services.AddSingleton<Wealth.DailyPriceState>();
        services.AddScoped<Wealth.DailyCoinPrices>();
        services.AddScoped<Wealth.MetalPrices>();
        services.AddScoped<Finance.PaymentSource>();
        services.AddScoped<Finance.FinanceService>();
        services.AddSingleton<PageLoads>();
        services.AddScoped<Finance.PlanService>();
        services.AddScoped<Finance.IdeaService>();
        services.AddScoped<Finance.HintService>();
        services.AddScoped<Finance.AdviceService>();
        services.AddScoped<Knowledge.KnowledgeService>();
        services.AddSingleton<Knowledge.KnowledgeCache>();
        services.AddScoped<Application.Finance.IMoneyFacts, Finance.MoneyFactsSource>();
        services.AddScoped<Application.Finance.IUnknownShops, Finance.UnknownShops>();
        services.AddScoped<Wealth.WealthService>();
        services.AddScoped<Privacy.PrivacyService>();

        // EZB-Referenzkurse für die Umrechnung von USD-Stablecoins
        services.AddHttpClient(EcbRatesClient.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(60));
        services.AddScoped(sp => new EcbRatesClient(sp.GetRequiredService<IHttpClientFactory>().CreateClient(EcbRatesClient.HttpClientName), configuration));

        services.AddScoped<IEcbRateSource>(sp => sp.GetRequiredService<EcbRatesClient>());

        // Kurshistorie der Börsen für fehlende Kurse (öffentlich, ohne Anmeldung)
        services.AddMarketPrices();

        services.AddHostedService(sp => ActivatorUtilities.CreateInstance<ExchangeRefreshService>(sp));

        return services;
    }

    private static void AddConnector<T>(this IServiceCollection services) where T : class, IExchangeConnector
    {
        services.AddScoped<T>();
        services.AddScoped<IExchangeConnector>(sp => sp.GetRequiredService<T>());
    }

    /// <summary>Automatischer Abruf; <c>Bitget:DailySync:Enabled=false</c> aus früheren Versionen gilt weiter.</summary>
    public static bool AutoRefreshEnabled(IConfiguration configuration) =>
        configuration.GetValue("Exchanges:AutoRefresh:Enabled", true) && configuration.GetValue("Bitget:DailySync:Enabled", true);
}
