using KryptoSteuer.Api;
using KryptoSteuer.Api.Ai;
using KryptoSteuer.Api.Bitcoin;
using KryptoSteuer.Api.Endpoints;
using KryptoSteuer.Api.Exchanges;
using KryptoSteuer.Api.Licensing;
using KryptoSteuer.Api.Market;
using KryptoSteuer.Api.Security;
using KryptoSteuer.Api.Social;
using KryptoSteuer.Application;
using KryptoSteuer.Application.Health;
using KryptoSteuer.Application.Licensing;
using KryptoSteuer.Importers;
using KryptoSteuer.Infrastructure;
using KryptoSteuer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddApplication();
builder.Services.AddInfrastructure();
builder.Services.AddImporters();
builder.Services.AddExchanges(builder.Configuration);
builder.Services.AddLicences();
builder.Services.AddBitcoinSources();
builder.Services.AddMarketSources();
builder.Services.AddAi();
builder.Services.AddSocial();
builder.Services.AddHostedService<WarmUp>();
builder.Services.AddHostedService<IdleTidy>();
builder.Services.AddQuietDebugging(builder.Configuration);
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));

var app = builder.Build();

app.UseOwnBrowserOnly();
app.UseQuietDebugging();

// Migrationen beim Start anwenden (in docker-compose.yml aktiviert); sonst bleibt die DB unberührt.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    try
    {
        await db.Database.MigrateAsync();
    }
    catch (Npgsql.NpgsqlException ex)
    {
        // Häufigster Fehler beim ersten lokalen Start: PostgreSQL läuft nicht. Klare Meldung statt roher Verbindungs-Exception.
        var csb = new Npgsql.NpgsqlConnectionStringBuilder(db.Database.GetConnectionString());
        throw new InvalidOperationException(
            $"Datenbank auf {csb.Host}:{csb.Port} nicht erreichbar ({ex.Message}). " +
            "Lokal starten mit: docker compose up -d postgres (Docker muss laufen), dann die API neu starten.", ex);
    }
}

if (app.Services.GetRequiredService<LicencePolicy>() is { Use: not DataUse.Private } policy)
{
    await using var scope = app.Services.CreateAsyncScope();
    await policy.EnsureNoOwnDataAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), CancellationToken.None);
}

// Rückweg von der Bank (docker-compose.yml). Klappt es nicht, startet die App trotzdem: Die Adresse lässt sich dann einfügen.
if (app.Configuration["Banking:ReturnCertificatePath"] is { Length: > 0 } certificates)
    try
    {
        KryptoSteuer.Api.Security.ReturnCertificate.Ensure(certificates, TimeProvider.System.GetUtcNow());
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException)
    {
        app.Logger.LogWarning(ex, "Das Zertifikat für den Rückweg von der Bank ließ sich nicht anlegen.");
    }

// Die OpenAPI-Spezifikation (/openapi/v1.json) ist die Quelle für den generierten Angular-Client.
app.MapOpenApi();

app.MapGet("/api/health", async (GetHealthUseCase getHealth, CancellationToken cancellationToken) =>
    {
        var report = await getHealth.ExecuteAsync(ApiInfo.Version, cancellationToken);
        var body = new HealthResponse(
            report.Status,
            report.DatabaseReachable ? "Up" : "Down",
            report.Version,
            report.TimeUtc);

        // 503 bei fehlender Datenbank, damit Docker-Healthchecks und Monitoring anschlagen.
        return report.IsHealthy
            ? Results.Ok(body)
            : Results.Json(body, statusCode: StatusCodes.Status503ServiceUnavailable);
    })
    .WithName("GetHealth")
    .WithSummary("Zustand der API und der Datenbankverbindung")
    .Produces<HealthResponse>(StatusCodes.Status200OK)
    .Produces<HealthResponse>(StatusCodes.Status503ServiceUnavailable);

// Gespeichertes gilt, bevor die Antwort hinausgeht.
app.Use((context, next) =>
{
    if (!HttpMethods.IsGet(context.Request.Method))
        context.Response.OnStarting(() =>
        {
            context.RequestServices.GetRequiredService<PageLoads>().Changed();
            return Task.CompletedTask;
        });
    return next(context);
});

app.MapAccountEndpoints();
app.MapImportEndpoints();
app.MapLedgerEndpoints();
app.MapExchangeEndpoints();
app.MapTaxEndpoints();
app.MapTaxReturnEndpoints();
app.MapReviewEndpoints();
app.MapSecurityEndpoints();
app.MapReportEndpoints();
app.MapBitcoinEndpoints();
app.MapForecastEndpoints();
app.MapChartEndpoints();
app.MapMarketEndpoints();
app.MapFredEndpoints();
app.MapLicenceEndpoints();
app.MapAiEndpoints();
app.MapRiskEndpoints();
app.MapSocialEndpoints();
app.MapNewsEndpoints();
app.MapWealthEndpoints();
app.MapFinanceEndpoints();
app.MapCoinEndpoints();
app.MapEquityEndpoints();
app.MapPrivacyEndpoints();
app.MapGet("/api/overview", async (KryptoSteuer.Application.Overview.OverviewService overview, CancellationToken cancellationToken) =>
        Results.Ok(await overview.GetAsync(cancellationToken)))
    .WithTags("Übersicht")
    .WithName("Overview")
    .WithSummary("Stand für die Startseite: Konten, Buchungen, Jahre, letzte Importe, Kurse und offene Befunde")
    .Produces<KryptoSteuer.Application.Overview.OverviewView>();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/openapi/v1.json", $"{KryptoSteuer.Application.ProductName.Short} API V1");
});
app.Run();

/// <summary>Sichtbar für <c>WebApplicationFactory&lt;Program&gt;</c> in den Integrationstests.</summary>
public partial class Program;
