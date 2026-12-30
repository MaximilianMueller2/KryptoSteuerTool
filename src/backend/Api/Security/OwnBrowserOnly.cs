using Microsoft.Extensions.Primitives;

namespace KryptoSteuer.Api.Security;

/// <summary>
/// Die App hat keine Anmeldung, weil sie nur auf dem eigenen Rechner erreichbar ist. Der Browser dort öffnet aber auch fremde Seiten, und die könnten im Hintergrund
/// Anfragen an <c>localhost</c> schicken. Ändern darf deshalb nur, was von der eigenen Oberfläche kommt. Lesen kann eine fremde Seite ohnehin nicht: Es gibt keine Freigabe (CORS).
/// Gegen umgelenkte Namen (DNS-Rebinding) hilft <c>AllowedHosts</c> in den Einstellungen.
/// </summary>
public static class OwnBrowserOnly
{
    public static IApplicationBuilder UseOwnBrowserOnly(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        var request = context.Request;
        if (!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method) && IsForeign(request.Headers["Sec-Fetch-Site"], request.Headers.Origin, request.Host.Host))
        {
            await Results.Problem(detail: "Diese Anfrage kam von einer anderen Webseite und wurde abgewiesen.", statusCode: StatusCodes.Status403Forbidden).ExecuteAsync(context);
            return;
        }

        // Kontostände und Umsätze sollen nicht als Kopie auf der Platte des Browsers liegen.
        context.Response.OnStarting(() =>
        {
            if (request.Path.StartsWithSegments("/api") && StringValues.IsNullOrEmpty(context.Response.Headers.CacheControl)) context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers.XContentTypeOptions = "nosniff";
            return Task.CompletedTask;
        });
        await next(context);
    });

    /// <summary>Programme wie das Skript für Scalable schicken keine der beiden Kopfzeilen; Browser schicken bei Änderungen immer mindestens eine.</summary>
    public static bool IsForeign(string? site, string? origin, string host)
    {
        if (!string.IsNullOrEmpty(site)) return site is not ("same-origin" or "none");
        if (string.IsNullOrEmpty(origin)) return false;
        return !Uri.TryCreate(origin, UriKind.Absolute, out var from) || !from.Host.Equals(host, StringComparison.OrdinalIgnoreCase);
    }
}
