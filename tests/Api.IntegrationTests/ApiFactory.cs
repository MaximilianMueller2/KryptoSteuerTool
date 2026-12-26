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
            }));
    }
}
