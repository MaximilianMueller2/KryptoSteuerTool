using KryptoSteuer.Api.Exchanges;
using System.Text;
using KryptoSteuer.Api.Prices;
using KryptoSteuer.Application.Accounts;
using KryptoSteuer.Application.Prices;
using KryptoSteuer.Application.Tax;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Rules;
using Microsoft.AspNetCore.Mvc;

namespace KryptoSteuer.Api.Endpoints;

public sealed record ManualPriceRequest(string Symbol, DateTimeOffset At, decimal EurPrice, string? Source);

public sealed record PriceResponse(Guid AssetId, DateTimeOffset At, decimal EurPrice, string Source);

public static class TaxEndpoints
{
    public static IEndpointRouteBuilder MapTaxEndpoints(this IEndpointRouteBuilder app)
    {
        var tax = app.MapGroup("/api/tax").WithTags("Steuer");

        tax.MapPost("/runs", async (TaxRunRequest request, TaxRunService service, CancellationToken cancellationToken) =>
            {
                if (!ValidYear(request.Year)) return InvalidYear();
                return Results.Ok(await service.RunAsync(request, cancellationToken));
            })
            .WithName("RunTax")
            .WithSummary("Berechnungslauf für ein Steuerjahr (speichert Parameter, Eingabe-Hash und Ergebnis-Snapshot; zeigt die Änderungen zum letzten Lauf)")
            .Produces<TaxRunResult>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        tax.MapPost("/loss-carry", async (TaxRunRequest request, TaxRunService service, CancellationToken cancellationToken) =>
                ValidYear(request.Year) ? Results.Ok(await service.LossCarryAsync(request, cancellationToken)) : InvalidYear())
            .WithName("ComputeLossCarry")
            .WithSummary("Verlustvortrag § 23 zu Beginn des Jahres aus den Vorjahren der importierten Daten berechnen")
            .Produces<LossCarryResult>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        tax.MapPost("/preview", async (TaxRunRequest request, TaxRunService service, CancellationToken cancellationToken) =>
                ValidYear(request.Year) ? Results.Ok(await service.PreviewAsync(request, cancellationToken)) : InvalidYear())
            .WithName("PreviewTax")
            .WithSummary("Ergebnis eines Steuerjahres berechnen, ohne zu speichern (Formularstrecke)")
            .Produces<TaxRunResult>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        var filings = tax.MapGroup("/filings");

        filings.MapPost("/", async (SaveFilingRequest request, TaxRunService service, CancellationToken cancellationToken) =>
            {
                if (request.Request is null || !ValidYear(request.Request.Year)) return InvalidYear();
                var run = await service.RunAsync(request.Request, cancellationToken, request);
                var filing = await service.GetFilingAsync(run.Id, cancellationToken);
                return Results.Created($"/api/tax/filings/{run.Id}", filing);
            })
            .WithName("SaveFiling")
            .WithSummary("Krypto-Report speichern: Jahr, Angaben und Ergebnis aller Konten als fester Stand")
            .Produces<FilingDetail>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        filings.MapGet("/", async (TaxRunService service, CancellationToken cancellationToken) => Results.Ok(await service.ListFilingsAsync(cancellationToken)))
            .WithName("ListFilings")
            .WithSummary("Gespeicherte Krypto-Reports, neueste zuerst (mit Hinweis, ob sich die Daten seitdem geändert haben)")
            .Produces<IReadOnlyList<FilingListItem>>();

        filings.MapGet("/{id:guid}", async (Guid id, TaxRunService service, CancellationToken cancellationToken) =>
                await service.GetFilingAsync(id, cancellationToken) is { } filing ? Results.Ok(filing) : Results.NotFound())
            .WithName("GetFiling")
            .WithSummary("Gespeicherter Krypto-Report mit allen Angaben und dem gespeicherten Ergebnis")
            .Produces<FilingDetail>()
            .Produces(StatusCodes.Status404NotFound);

        filings.MapDelete("/{id:guid}", async (Guid id, TaxRunService service, CancellationToken cancellationToken) =>
                await service.DeleteFilingAsync(id, cancellationToken) ? Results.NoContent() : Results.NotFound())
            .WithName("DeleteFiling")
            .WithSummary("Krypto-Report löschen (mit Audit-Eintrag; Buchungen bleiben unverändert)")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound);

        tax.MapGet("/runs/{id:guid}", async (Guid id, TaxRunService service, CancellationToken cancellationToken) =>
                await service.GetAsync(id, cancellationToken) is { } run ? Results.Ok(run) : Results.NotFound())
            .WithName("GetTaxRun")
            .WithSummary("Gespeicherten Berechnungslauf lesen")
            .Produces<TaxRunResult>()
            .Produces(StatusCodes.Status404NotFound);

        // Einzelaufstellung aller Veräußerungen eines Jahres (live aus den Buchungen, deterministisch).
        tax.MapGet("/years/{year:int}/disposals.csv", async (
                int year, bool? reform, ConsumptionMethod? method, TaxRunService service, IAccountRepository accounts, CancellationToken cancellationToken) =>
            {
                if (!ValidYear(year)) return WrongYear();
                var report = await BuildReportAsync(year, reform, method, service, accounts, cancellationToken);
                // BOM, damit Excel UTF-8 erkennt.
                var bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetPreamble().Concat(Encoding.UTF8.GetBytes(report.ToCsv())).ToArray();
                return Results.File(bytes, "text/csv; charset=utf-8", $"einzelaufstellung-{year}.csv");
            })
            .WithName("DisposalsCsv")
            .WithSummary("Einzelaufstellung der Veräußerungen eines Jahres als CSV (deutsches Zahlenformat)")
            .Produces(StatusCodes.Status200OK, contentType: "text/csv");

        tax.MapGet("/years/{year:int}/disposals", async (
                int year, bool? reform, ConsumptionMethod? method, TaxRunService service, IAccountRepository accounts, CancellationToken cancellationToken) =>
                ValidYear(year) ? Results.Ok(await BuildReportAsync(year, reform, method, service, accounts, cancellationToken)) : WrongYear())
            .WithName("Disposals")
            .WithSummary("Einzelaufstellung der Veräußerungen eines Jahres (JSON, auf Cent gerundet)")
            .Produces<DisposalReport>();

        tax.MapGet("/holdings", async (TaxRunService service, IAccountRepository accounts, ExchangeHub hub, TimeProvider clock, CancellationToken cancellationToken) =>
            {
                // Bestand heute: alle Buchungen, ohne Jahresgrenze.
                var computed = await service.ComputeAsync(TaxRunRequest.Current(clock), cancellationToken);
                var names = (await accounts.ListAsync(cancellationToken)).ToDictionary(a => a.Id, a => a.Name);
                var lastBooking = computed.Input.Transactions.GroupBy(t => t.AccountId).ToDictionary(g => g.Key, g => g.Max(t => t.TimestampUtc));
                var standings = await hub.StandingsAsync(lastBooking, cancellationToken);
                return Results.Ok(HoldingsReport.Build(computed.Result, computed.Input.Assets, names, computed.Input.Transactions, KryptoSteuer.TaxEngine.Time.BerlinTime.DateOf(clock.GetUtcNow()), standings));
            })
            .WithName("Holdings")
            .WithSummary("Aktueller Bestand je Konto und Asset: Menge von der Börse, wenn sie verbunden ist, Kaufpreis und Haltefrist aus den Buchungen")
            .Produces<IReadOnlyList<HoldingView>>();

        var prices = app.MapGroup("/api/prices").WithTags("Kurse");

        prices.MapPost("/ecb", async (IFormFile file, PriceService service, CancellationToken cancellationToken) =>
            {
                await using var stream = file.OpenReadStream();
                using var buffer = new MemoryStream();
                await stream.CopyToAsync(buffer, cancellationToken);
                try
                {
                    return Results.Ok(await service.ImportEcbAsync(EcbRatesClient.ExtractCsv(buffer.ToArray()), cancellationToken));
                }
                catch (Exception ex) when (ex is FormatException or InvalidDataException)
                {
                    return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
                }
            })
            .DisableAntiforgery()
            .WithName("ImportEcbRates")
            .WithSummary("EZB-Referenzkurse importieren (Datei eurofxref-hist.csv oder .zip); EUR-Kurs für USD-Stablecoins")
            .Accepts<IFormFile>("multipart/form-data")
            .Produces<EcbImportResult>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        prices.MapPost("/ecb/fetch", async (EcbRatesClient client, PriceService service, ILoggerFactory loggers, CancellationToken cancellationToken) =>
            {
                try
                {
                    return Results.Ok(await service.ImportEcbAsync(await client.FetchCsvAsync(cancellationToken), cancellationToken));
                }
                catch (Exception ex) when (ex is HttpRequestException or InvalidDataException or FormatException or TaskCanceledException)
                {
                    // Die technische Ursache steht im Log; in der Oberfläche hilft sie niemandem weiter.
                    loggers.CreateLogger("KryptoSteuer.Prices").LogWarning(ex, "Abruf der EZB-Kurse fehlgeschlagen");
                    return Results.Problem(
                        detail: ex is HttpRequestException or TaskCanceledException
                            ? "Die Europäische Zentralbank ist gerade nicht erreichbar. Prüfe deine Internetverbindung."
                            : "Die Europäische Zentralbank hat eine unerwartete Antwort geschickt.",
                        statusCode: StatusCodes.Status502BadGateway);
                }
            })
            .WithName("FetchEcbRates")
            .WithSummary("EZB-Referenzkurse online abrufen und importieren")
            .Produces<EcbImportResult>()
            .ProducesProblem(StatusCodes.Status502BadGateway);

        prices.MapPost("/fill", async (PriceFiller filler, CancellationToken cancellationToken) => Results.Ok(await filler.FillAsync(cancellationToken)))
            .WithName("FillPrices")
            .WithSummary("Fehlende EUR-Kurse selbst ermitteln (EZB, Kurshistorie der Börsen); übertragen werden nur Coin und Zeitpunkt")
            .Produces<PriceFillResult>();

        prices.MapPut("/", async (ManualPriceRequest request, PriceService service, CancellationToken cancellationToken) =>
            {
                try
                {
                    var p = await service.SetManualAsync(request.Symbol, request.At, request.EurPrice, request.Source, cancellationToken);
                    return Results.Ok(new PriceResponse(p.AssetId, p.TimestampUtc, p.EurPrice, p.Source));
                }
                catch (ArgumentException ex)
                {
                    return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
                }
            })
            .WithName("SetManualPrice")
            .WithSummary("EUR-Kurs von Hand eintragen (mit Quelle)")
            .Produces<PriceResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        prices.MapGet("/", async (string? symbol, IPriceStore store, CancellationToken cancellationToken) =>
            {
                Guid? assetId = null;
                if (!string.IsNullOrWhiteSpace(symbol))
                    assetId = (await store.GetAssetsAsync(cancellationToken)).FirstOrDefault(a => a.Symbol.Equals(symbol, StringComparison.OrdinalIgnoreCase))?.Id;
                var list = await store.ListAsync(assetId, cancellationToken);
                return Results.Ok(list.Select(p => new PriceResponse(p.AssetId, p.TimestampUtc, p.EurPrice, p.Source)));
            })
            .WithName("ListPrices")
            .WithSummary("Gespeicherte EUR-Kurse (höchstens 5.000)")
            .Produces<IEnumerable<PriceResponse>>();

        return app;
    }

    internal static bool ValidYear(int year) => year is >= 2009 and <= 2100;

    internal static IResult WrongYear() => Results.Problem(detail: "Steuerjahr außerhalb des gültigen Bereichs.", statusCode: StatusCodes.Status400BadRequest);

    private static IResult InvalidYear() =>
        Results.Problem(detail: "Steuerjahr außerhalb des gültigen Bereichs.", statusCode: StatusCodes.Status400BadRequest);

    private static async Task<DisposalReport> BuildReportAsync(
        int year, bool? reform, ConsumptionMethod? method, TaxRunService service, IAccountRepository accounts, CancellationToken cancellationToken)
    {
        var request = new TaxRunRequest { Year = year, ApplyReform2027 = reform ?? false, Method = method ?? ConsumptionMethod.Fifo };
        var computed = await service.ComputeAsync(request, cancellationToken);
        var names = (await accounts.ListAsync(cancellationToken)).ToDictionary(a => a.Id, a => a.Name);
        return DisposalReport.Build(year, computed.Result, computed.Input.Assets, names);
    }
}
