using KryptoSteuer.Application.Accounts;
using KryptoSteuer.Application.Health;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Application.Overview;
using KryptoSteuer.Application.Prices;
using KryptoSteuer.Application.Reports;
using KryptoSteuer.Application.Tax;
using Microsoft.Extensions.DependencyInjection;

namespace KryptoSteuer.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<GetHealthUseCase>();
        services.AddSingleton<ImportGate>();
        services.AddScoped<ImportService>();
        services.AddScoped<AccountUseCases>();
        services.AddScoped<PriceService>();
        services.AddSingleton<PriceFillState>();
        services.AddScoped<PriceFiller>();
        services.AddSingleton<TaxDataCache>();
        services.AddScoped<TaxRunService>();
        services.AddScoped<ReviewService>();
        services.AddSingleton<Securities.SecurityRowCache>();
        services.AddScoped<Securities.SecurityService>();
        services.AddScoped<CoinTrailService>();
        services.AddScoped<ReportService>();
        services.AddScoped<OverviewService>();
        services.AddSingleton<Ledger.LedgerMemory>();
        services.AddScoped<Ledger.LedgerService>();
        services.AddScoped<Imports.BatchImportService>();
        services.AddSingleton<TaxReturns.ProtectedJson>();
        services.AddScoped<TaxReturns.Wages.WageDocumentService>();
        services.AddScoped<TaxReturns.ReceiptService>();
        services.AddSingleton<TaxReturns.IReturnSender, TaxReturns.NotYetRegistered>();
        services.AddScoped<TaxReturns.TaxReturnService>();
        services.AddSingleton<Bitcoin.BitcoinRefreshState>();
        services.AddSingleton<Bitcoin.BitcoinRefresher>();
        services.AddScoped<Bitcoin.BitcoinService>();
        services.AddSingleton<Bitcoin.ForecastCache>();
        services.AddSingleton<Bitcoin.ForecastRefresher>();
        services.AddSingleton<Bitcoin.WeekCandleCache>();
        services.AddScoped<Bitcoin.WeekCandles>();
        services.AddScoped<Bitcoin.ForecastService>();
        services.AddSingleton<Charting.ChartCache>();
        services.AddScoped<Charting.ChartService>();
        services.AddSingleton<Charting.DayRangeCache>();
        services.AddScoped<Charting.DayRanges>();
        services.AddSingleton<Charting.AssetCandleBook>();
        services.AddScoped<Charting.AssetChartService>();
        services.AddScoped<Charting.ChartValues>();
        services.AddSingleton<Social.SocialGate>();
        services.AddScoped<Social.SocialService>();
        services.AddSingleton<News.NewsState>();
        services.AddScoped<News.NewsService>();
        services.AddSingleton<Ai.AiRunner>();
        services.AddSingleton<Ai.AiBlendCache>();
        services.AddScoped<Ai.IAiSubject, Ai.BitcoinSubject>();
        services.AddScoped<Ai.IAiSubject, Ai.AssetSubject>();
        services.AddScoped<Ai.IAiSubject, Ai.EquitySubject>();
        services.AddScoped<Ai.AiService>();
        services.AddSingleton<Market.MarketState>();
        services.AddSingleton<Assets.IndicatorCache>();
        services.AddScoped<Assets.IndicatorService>();
        services.AddSingleton<Assets.FactorCache>();
        services.AddSingleton<Assets.StoryCache>();
        services.AddScoped<Assets.AssetStoryService>();
        services.AddScoped<Assets.FactorBuilder>();
        services.AddScoped<Assets.FactorService>();
        services.AddSingleton<Assets.AssetForecastCache>();
        services.AddScoped<Assets.AssetForecastService>();
        services.AddSingleton<Risk.RiskCache>();
        services.AddSingleton<Risk.RiskRunner>();
        services.AddScoped<Risk.RiskService>();
        services.AddSingleton<Finance.MoneyAiRunner>();
        services.AddScoped<Finance.MoneyAiService>();
        services.AddSingleton<Finance.ShopSortRunner>();
        services.AddScoped<Finance.ShopSortService>();
        services.AddSingleton<Market.MarketRefresher>();
        services.AddScoped<Market.MarketService>();
        services.AddScoped<Coins.CoinService>();
        return services;
    }
}
