using KryptoSteuer.Application.Licensing;
using KryptoSteuer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace KryptoSteuer.Api.Licensing;

/// <summary>Sitzt vor jedem Abruf von Marktdaten und lässt nur durch, was die Bedingungen der Quelle hergeben. Abrufe eigener Konten betrifft das nicht.</summary>
public sealed class LicenceGate(DataLicence licence, LicencePolicy policy) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        policy.Allows(licence) ? base.SendAsync(request, cancellationToken) : throw new LicenceException(licence);
}

public static class LicenceExtensions
{
    public static IServiceCollection AddLicences(this IServiceCollection services) =>
        services.AddSingleton(sp =>
        {
            var configuration = sp.GetRequiredService<IConfiguration>();
            return LicencePolicy.Parse(configuration["Licences:Use"], configuration["Licences:Granted"]);
        });

    /// <param name="url">Die übliche Adresse der Quelle. Eine geänderte Adresse ändert nichts an den Bedingungen.</param>
    public static IHttpClientBuilder AddLicenceGate(this IHttpClientBuilder builder, string url)
    {
        var licence = DataLicences.Of(new Uri(url));
        return builder.AddHttpMessageHandler(sp => new LicenceGate(licence, sp.GetRequiredService<LicencePolicy>()));
    }

    /// <summary>Eine öffentliche Fassung startet nie mit der Datenbank eines Menschen: Sie enthielte sein Vermögen, und eine Anmeldung hat die App nicht.</summary>
    public static async Task EnsureNoOwnDataAsync(this LicencePolicy policy, AppDbContext db, CancellationToken cancellationToken)
    {
        if (policy.Use != DataUse.Private && await db.Accounts.AnyAsync(cancellationToken))
            throw new InvalidOperationException("Licences:Use steht auf öffentlich, aber die Datenbank enthält eigene Konten. Eine öffentliche Fassung braucht eine eigene, leere Datenbank (docs/32-konformitaet.md).");
    }
}
