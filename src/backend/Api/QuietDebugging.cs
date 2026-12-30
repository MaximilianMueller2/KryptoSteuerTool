using System.Diagnostics;
using Microsoft.Extensions.Http;

namespace KryptoSteuer.Api;

/// <summary>
/// Solange ein Debugger angehängt ist, brechen Abrufe nicht von selbst ab. Sonst hält die IDE ständig bei <see cref="OperationCanceledException"/> an:
/// Zeitlimits laufen auch an einem Haltepunkt weiter, und der Browser bricht Anfragen ab, sobald jemand die Seite wechselt oder neu lädt.
/// Von Hand schaltbar über <c>Debugging:Quiet</c>. Das Beenden der App bricht weiterhin alles ab.
/// </summary>
public static class QuietDebugging
{
    /// <summary>Lang genug für jeden Haltepunkt; eine Verbindung, die nie antwortet, endet trotzdem irgendwann.</summary>
    public static readonly TimeSpan Limit = TimeSpan.FromHours(1);

    public static bool IsOn(IConfiguration configuration) => configuration.GetValue("Debugging:Quiet", Debugger.IsAttached);

    public static IServiceCollection AddQuietDebugging(this IServiceCollection services, IConfiguration configuration)
    {
        // Nach allen anderen Einstellungen, denn jeder Dienst setzt sein eigenes Zeitlimit.
        if (IsOn(configuration))
            services.PostConfigureAll<HttpClientFactoryOptions>(o => o.HttpClientActions.Add(client => client.Timeout = Limit));
        return services;
    }

    public static void UseQuietDebugging(this WebApplication app)
    {
        if (!IsOn(app.Configuration)) return;
        app.Logger.LogInformation("Debugger angehängt: Zeitlimits sind verlängert, und abgebrochene Anfragen laufen zu Ende.");
        app.Use((context, next) =>
        {
            context.RequestAborted = app.Lifetime.ApplicationStopping;
            return next(context);
        });
    }
}
