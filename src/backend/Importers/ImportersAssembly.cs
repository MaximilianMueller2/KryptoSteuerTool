using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Importers.Bitget;
using KryptoSteuer.Importers.Bitvavo;
using KryptoSteuer.Importers.Bybit;
using KryptoSteuer.Importers.Common;
using KryptoSteuer.Importers.GenericCsv;
using KryptoSteuer.Importers.Scalable;
using KryptoSteuer.Importers.TradeRepublic;
using Microsoft.Extensions.DependencyInjection;

namespace KryptoSteuer.Importers;

/// <summary>Anker für Assembly-Verweise (z. B. in Architekturtests).</summary>
[ExcludeFromCodeCoverage]
public static class ImportersAssembly
{
    public static Assembly Value => typeof(ImportersAssembly).Assembly;

    /// <summary>Registriert alle Importer. Neue Quelle: hier eine Zeile ergänzen (siehe docs/04-importe.md).</summary>
    public static IServiceCollection AddImporters(this IServiceCollection services)
    {
        services.AddSingleton<IImporter, GenericCsvImporter>();
        services.AddSingleton<IImporter, BitgetApiImporter>();
        services.AddSingleton<IImporter, BitgetCsvImporter>();
        services.AddSingleton<IImporter, TradeRepublicCsvImporter>();
        services.AddSingleton<IImporter, BitvavoCsvImporter>();
        services.AddSingleton<IImporter, BitvavoApiImporter>();
        services.AddSingleton<IImporter, BybitApiImporter>();
        services.AddSingleton<IImporter, Kraken.KrakenApiImporter>();
        services.AddSingleton<IImporter, Kraken.KrakenFuturesImporter>();
        services.AddSingleton<IImporter, Coinbase.CoinbaseApiImporter>();
        services.AddSingleton<IImporter, Bybit.BybitCsvImporter>();
        services.AddSingleton<IImporter, Kraken.KrakenCsvImporter>();
        services.AddSingleton<IImporter, Coinbase.CoinbaseCsvImporter>();
        services.AddSingleton<IImporter, ScalableCsvImporter>();
        services.AddSingleton<KryptoSteuer.Application.Tax.IOpeningBalanceReader, BitgetOpeningBalances>();
        services.AddSingleton<KryptoSteuer.Application.Securities.ISecurityRowReader, TradeRepublicSecurityRows>();
        services.AddSingleton<KryptoSteuer.Application.Securities.ISecurityRowReader, ScalableSecurityRows>();
        services.AddSingleton<KryptoSteuer.Application.TaxReturns.Wages.IPdfTextReader, Wages.PdfPigTextReader>();
        services.AddSingleton<KryptoSteuer.Application.TaxReturns.Wages.IScanTextReader, Scans.TesseractReader>();
        return services;
    }
}
