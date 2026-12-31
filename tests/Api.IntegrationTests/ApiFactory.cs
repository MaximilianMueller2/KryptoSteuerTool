using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Startet die echte API mit einem frei wählbaren Postgres-Connection-String.</summary>
public sealed class ApiFactory(string connectionString, bool migrate = false) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Postgres"] = connectionString,
                ["Database:MigrateOnStartup"] = migrate.ToString(),
                ["Exchanges:AutoRefresh:Enabled"] = "false",
                ["WarmUp:Enabled"] = "false",
                // Die ersten Kanäle sind vorgegeben; Tests ohne eigene Antworten sollen niemanden anfragen.
                ["Social:TelegramUrl"] = "http://127.0.0.1:9",
                ["Social:FeedUrl"] = "http://127.0.0.1:9",
            }));
    }
}
