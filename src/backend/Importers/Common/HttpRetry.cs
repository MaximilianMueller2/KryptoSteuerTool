using System.Net;

namespace KryptoSteuer.Importers.Common;

/// <summary>Wann eine Börse noch einmal gefragt wird.</summary>
/// <param name="Attempts">Höchstens so viele Versuche insgesamt.</param>
/// <param name="WhenLimited">Auch bei HTTP 429; aus, wenn weitere Aufrufe zur Sperre führen.</param>
/// <param name="Doubling">Wartezeit verdoppeln (1, 2, 4 s …) statt je Versuch eine Sekunde mehr.</param>
internal sealed record RetryRule(int Attempts, bool WhenLimited = false, bool Doubling = false)
{
    public TimeSpan Pause(int attempt) => TimeSpan.FromSeconds(Doubling ? 1L << (attempt - 1) : attempt);
}

/// <summary>Gemeinsames Wiederholen bei Störungen: Serverfehler, auf Wunsch „zu viele Anfragen“ und Meldungen im Text der Antwort.</summary>
internal static class HttpRetry
{
    /// <summary>Länger wartet niemand; dann versucht es der nächste Abruf.</summary>
    private static readonly TimeSpan MaxPause = TimeSpan.FromMinutes(1);

    /// <param name="request">Baut die Anfrage je Versuch neu: Zeitstempel und Signatur gelten nur einmal.</param>
    /// <param name="busy">Erkennt eine Überlastung, die die Börse mit HTTP 200 meldet.</param>
    public static async Task<HttpResponseMessage> SendAsync(
        HttpClient http, Func<Task<HttpRequestMessage>> request, RetryRule rule, Func<TimeSpan, CancellationToken, Task> delay, CancellationToken cancellationToken, Func<string, bool>? busy = null)
    {
        for (var attempt = 1; ; attempt++)
        {
            using var message = await request();
            var response = await http.SendAsync(message, cancellationToken);
            var again = (int)response.StatusCode >= 500 || (rule.WhenLimited && response.StatusCode == HttpStatusCode.TooManyRequests)
                || (busy is not null && response.IsSuccessStatusCode && busy(await response.Content.ReadAsStringAsync(cancellationToken)));
            if (!again || attempt >= rule.Attempts) return response;
            var pause = response.Headers.RetryAfter?.Delta ?? rule.Pause(attempt);
            response.Dispose();
            await delay(pause < MaxPause ? pause : MaxPause, cancellationToken);
        }
    }
}
