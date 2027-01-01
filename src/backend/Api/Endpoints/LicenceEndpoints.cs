using KryptoSteuer.Application.Licensing;

namespace KryptoSteuer.Api.Endpoints;

/// <param name="Shown">Ob die App die Quelle in der jetzigen Einstellung abruft.</param>
public sealed record LicenceRow(string Id, string Name, string Data, Permission Public, Permission Commercial, string Reason, string? Terms, string? Credit, LicenceBasis Basis, bool Shown);

public sealed record LicenceView(DataUse Use, IReadOnlyList<LicenceRow> Sources);

public static class LicenceEndpoints
{
    public static void MapLicenceEndpoints(this IEndpointRouteBuilder app) =>
        app.MapGet("/api/licences", (LicencePolicy policy) =>
                new LicenceView(policy.Use, [.. DataLicences.All.Select(l => new LicenceRow(l.Id, l.Name, l.Data, l.Public, l.Commercial, l.Reason, l.Terms, l.Credit, l.Basis, policy.Allows(l)))]))
            .WithTags("Lizenzen").WithName("Licences").WithSummary("Was jede Datenquelle erlaubt: privat, öffentlich, gewerblich").Produces<LicenceView>();
}
