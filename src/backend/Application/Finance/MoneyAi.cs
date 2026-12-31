using System.Text.Json;
using System.Text.RegularExpressions;
using KryptoSteuer.Application.Ai;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace KryptoSteuer.Application.Finance;

/// <summary>Einwilligung, gerundete eigene Finanzdaten an genau einen Anbieter zu senden. Ohne sie geht nichts hinaus.</summary>
/// <param name="Version">Fassung des Einwilligungstextes (<see cref="MoneyAiService.Terms"/>); ändert sich, was gesendet wird, gilt eine alte nicht mehr.</param>
public sealed record AiConsent(string Provider, int Version, DateTimeOffset GivenAtUtc);

/// <param name="Consent"><c>null</c>: ausgeschaltet. Das ist die Vorgabe.</param>
public sealed record MoneyAiSettings(AiConsent? Consent);

/// <param name="Steps">Was der Nutzer selbst tun kann.</param>
/// <param name="Missing">Was für eine bessere Antwort fehlt.</param>
/// <param name="Unproven">Eurobeträge der Antwort, die weder in den Daten noch in der Frage stehen.</param>
/// <param name="Sent">Die Daten, die mitgingen.</param>
public sealed record MoneyAnswer(Guid Id, DateTimeOffset AtUtc, string Provider, string Model, string Question, string Answer, IReadOnlyList<string> Steps, string? Missing, IReadOnlyList<string> Unproven, decimal? CostUsd, string Sent);

public sealed record MoneyAnswers(IReadOnlyList<MoneyAnswer> All);

/// <param name="Terms">Fassung des Textes, dem zugestimmt wird.</param>
/// <param name="Answers">Neueste zuerst.</param>
public sealed record MoneyAiView(IReadOnlyList<AiProviderView> Providers, int Terms, AiConsent? Consent, bool Running, string? Error, IReadOnlyList<MoneyAnswer> Answers);

/// <param name="Mark">Kommt mit der Frage zurück: So geht nur hinaus, was zu sehen war.</param>
public sealed record MoneyAiInput(string Instructions, string Data, string Mark, bool Refreshing);

public enum MoneyAiObstacle { Invalid, NoConsent, Conflict }

public sealed record MoneyAiRefusal(MoneyAiObstacle Kind, string Text);

/// <summary>Port: eigene Zahlen aus Bank und Plan.</summary>
public interface IMoneyFacts
{
    /// <returns><c>null</c> ohne Umsätze einer verbundenen Bank.</returns>
    Task<MoneyFacts?> LoadAsync(CancellationToken cancellationToken);
}

public sealed class MoneyAiRunner(IServiceScopeFactory scopes, ILogger<MoneyAiRunner> logger) : AiJob(scopes, logger)
{
    /// <returns><c>false</c>, wenn schon eine Frage läuft.</returns>
    internal bool Start(AiConsent consent, string question, string data) => Start(services => services.GetRequiredService<MoneyAiService>().AnswerAsync(consent, question, data, CancellationToken.None));
}

/// <summary>Beantwortet einzelne Fragen zu den eigenen Finanzen. Ausgeschaltet, bis der Nutzer einwilligt; danach nur auf Knopfdruck, nie von selbst.</summary>
public sealed class MoneyAiService(IFinanceStore store, IMoneyFacts facts, AiService ai, MoneyAiRunner runner, TimeProvider clock)
{
    /// <summary>Erhöhen, sobald mehr oder anderes gesendet wird oder der Einwilligungstext sich ändert. Dann muss der Nutzer neu zustimmen.</summary>
    public const int Terms = 4;
    private const int Kept = 30;

    public async Task<MoneyAiView> GetAsync(CancellationToken cancellationToken)
    {
        // Erst der Zustand, dann die Liste: So fehlt eine gerade fertige Antwort höchstens in einer Antwort, die noch „läuft“ sagt.
        var (running, error, _) = runner.State;
        return new(await ai.ProvidersAsync(cancellationToken), Terms, await ConsentAsync(cancellationToken), running, error, (await store.ReadAsync<MoneyAnswers>(FinanceDocuments.AiAnswers, cancellationToken))?.All ?? []);
    }

    /// <summary>Genau das, was hinausginge. Entsteht auf dem eigenen Rechner und geht auch ohne Einwilligung, damit man vorher sieht, worum es geht.</summary>
    public async Task<MoneyAiInput?> InputAsync(CancellationToken cancellationToken)
    {
        if (await facts.LoadAsync(cancellationToken) is not { } known) return null;
        var data = MoneyBrief.Write(known);
        return new(MoneyPrompt.Instructions, data, MoneyBrief.Mark(MoneyPrompt.Instructions, data), known.Refreshing);
    }

    /// <param name="terms">Fassung, die der Nutzer gelesen hat.</param>
    public async Task<MoneyAiRefusal?> AgreeAsync(string? provider, int terms, CancellationToken cancellationToken)
    {
        if (provider is null || ai.Analyst(provider) is null) return new(MoneyAiObstacle.Invalid, "Diesen Anbieter kennt die App nicht.");
        if (terms != Terms) return new(MoneyAiObstacle.Conflict, "Der Text der Einwilligung hat sich geändert. Bitte lade die Seite neu und lies ihn noch einmal.");
        await store.UpdateAsync<MoneyAiSettings>(FinanceDocuments.AiConsent, _ => new(new(provider, Terms, clock.GetUtcNow())), cancellationToken);
        return null;
    }

    public Task RevokeAsync(CancellationToken cancellationToken) => store.UpdateAsync<MoneyAiSettings>(FinanceDocuments.AiConsent, _ => new((AiConsent?)null), cancellationToken);

    /// <param name="mark">Kennzeichen des Textes, den der Nutzer sehen konnte.</param>
    public async Task<MoneyAiRefusal?> AskAsync(string? question, string? mark, CancellationToken cancellationToken)
    {
        if (await ConsentAsync(cancellationToken) is not { } consent) return new(MoneyAiObstacle.NoConsent, "Fragen an die KI sind ausgeschaltet. Dafür brauchen wir zuerst deine Einwilligung.");
        if (MoneyBrief.Reject(question) is { } reason) return new(MoneyAiObstacle.Invalid, reason);
        if (ai.Analyst(consent.Provider) is not { } analyst || !await ai.HasKeyAsync(analyst, cancellationToken)) return new(MoneyAiObstacle.Invalid, "Für diesen Anbieter ist kein Schlüssel hinterlegt.");
        if (await InputAsync(cancellationToken) is not { } input) return new(MoneyAiObstacle.Invalid, "Dafür braucht die App zuerst die Umsätze deines Bankkontos.");
        if (input.Mark != mark) return new(MoneyAiObstacle.Conflict, "Deine Zahlen haben sich gerade geändert. Sieh dir den neuen Text an und sende die Frage noch einmal.");
        return runner.Start(consent, question!.Trim(), input.Data) ? null : new(MoneyAiObstacle.Conflict, "Es läuft schon eine Frage.");
    }

    internal async Task AnswerAsync(AiConsent consent, string question, string data, CancellationToken cancellationToken)
    {
        var analyst = ai.Analyst(consent.Provider) ?? throw new AiException("Diesen Anbieter kennt die App nicht.");
        var model = (await ai.ModelsAsync(analyst, cancellationToken))[0].Id;
        // Letzte Prüfung unmittelbar vor dem Senden: Seit dem Klick kann der Nutzer widerrufen haben.
        if (await ConsentAsync(cancellationToken) != consent) throw new AiException("Du hast die Einwilligung geändert. Es wurde nichts gesendet.");
        var reply = await ai.AskAsync(analyst, model, MoneyPrompt.Instructions, MoneyPrompt.Input(data, question), MoneyPrompt.Schema, cancellationToken, search: false);
        var (answer, steps, missing) = MoneyPrompt.Read(reply);
        var saved = new MoneyAnswer(Guid.NewGuid(), clock.GetUtcNow(), analyst.Id, reply.Model, question, answer, steps, missing, MoneyPrompt.Unproven([answer, .. steps], data + question), reply.CostUsd, data);
        await store.UpdateAsync<MoneyAnswers>(FinanceDocuments.AiAnswers, before => new([saved, .. (before?.All ?? []).Take(Kept - 1)]), cancellationToken);
    }

    /// <param name="id">Ohne Angabe alle.</param>
    public Task DeleteAsync(Guid? id, CancellationToken cancellationToken) =>
        store.UpdateAsync<MoneyAnswers>(FinanceDocuments.AiAnswers, before => new(id is null ? [] : [.. (before?.All ?? []).Where(a => a.Id != id)]), cancellationToken);

    /// <returns><c>null</c>, wenn nie eingewilligt, widerrufen, nicht lesbar, zu einem älteren Text oder für einen anderen Anbieter als den, mit dem die App gerade arbeitet.</returns>
    internal async Task<AiConsent?> ConsentAsync(CancellationToken cancellationToken) =>
        (await store.ReadAsync<MoneyAiSettings>(FinanceDocuments.AiConsent, cancellationToken))?.Consent is { Version: Terms } consent && (await ai.ActiveAsync(cancellationToken) is not { } active || active.Id == consent.Provider) ? consent : null;
}

/// <summary>Auftrag, Antwortform und Prüfung der Antwort.</summary>
public static partial class MoneyPrompt
{
    private const int MostSteps = 5, LongestAnswer = 4_000, LongestStep = 600;

    public const string Instructions = """
        Du beantwortest eine einzelne Frage einer Privatperson in Deutschland zu ihrem Haushalt: Einnahmen, Ausgaben, Verträge, Rücklagen und Sparziele. Sie hat kein Fachwissen. Du bekommst gerundete Summen, die ihre Finanz-App berechnet hat, und die Frage.
        Du kannst nicht im Web suchen und weißt nichts über die Person außer dem, was hier steht.

        Regeln:
        - Schreibe Deutsch, duze, in kurzen, einfachen Sätzen. Beginne mit der Antwort, nicht mit einer Einleitung. Erkläre Fachbegriffe mit wenigen Worten. Nutze keine Formatierung.
        - Verwende die Beträge so, wie sie dastehen. Rechnest du damit weiter, nenne den Rechenweg im selben Satz. Erfinde keine Zahl.
        - Steht etwas nicht in den Daten oder als „unbekannt“, sage das, statt zu schätzen.
        - Nenne keine Vergleichspreise, keine heutigen Zinssätze, keine Fristen und keine Gesetze als Tatsache, die du nicht aus den Daten kennst. Sage stattdessen, wo man das nachsieht.
        - Gib keine Anlageberatung. Empfiehl keine Anlageklasse wie Aktien, Fonds, Anleihen, Gold oder Krypto, keinen Anteil am Vermögen, keinen Zeitpunkt und kein Produkt, und rate nicht zum Kaufen, Verkaufen oder Halten. Sage voraus, was jemand sparen kann, nie, was eine Anlage bringt. Fragt die Person danach, sage in einem Satz, dass du dazu nichts sagst, und nenne die Verbraucherzentrale oder eine zugelassene Beratung.
        - Nenne keine Banken, Versicherer oder anderen Anbieter und beurteile nicht, welche Versicherung die Person braucht.
        - Gib keine Steuer- oder Rechtsberatung. Verweise dafür auf Steuerberatung, Lohnsteuerhilfe oder Verbraucherzentrale.
        - Klingt die Frage nach einer Notlage, etwa Schulden, die nicht mehr zu bezahlen sind, nenne als Erstes die kostenlose Schuldnerberatung von Wohlfahrtsverbänden oder Verbraucherzentrale.
        - Hat die Frage nichts mit den eigenen Finanzen zu tun, sage kurz, dass du nur dazu etwas sagen kannst.

        Felder der Antwort:
        - answer: die Antwort in zwei bis acht Sätzen.
        - steps: null bis fünf Dinge, die die Person selbst tun kann, das Wirksamste zuerst, je ein bis zwei Sätze. Leer, wenn es nichts zu tun gibt.
        - missing: was für eine bessere Antwort fehlt, in einem Satz. Leer, wenn nichts fehlt.
        """;

    internal static readonly string Schema = JsonSerializer.Serialize(AiSchema.Object(new { answer = AiSchema.Text, steps = AiSchema.List(AiSchema.Text), missing = AiSchema.Text }));

    public static string Input(string data, string question) => $"{data}\nFrage: {question}";

    /// <exception cref="AiException">Keine verwertbare Antwort.</exception>
    public static (string Answer, IReadOnlyList<string> Steps, string? Missing) Read(AiReply reply)
    {
        try
        {
            using var doc = JsonDocument.Parse(reply.Json);
            var root = doc.RootElement;
            var answer = Cut(root.GetProperty("answer").GetString(), LongestAnswer);
            if (answer.Length == 0) throw new AiException("Die KI hat keine verwertbare Antwort geliefert. Ein neuer Versuch kann helfen.", reply.CostUsd);
            var steps = root.GetProperty("steps").EnumerateArray().Select(s => Cut(s.GetString(), LongestStep)).Where(s => s.Length > 0).Take(MostSteps).ToList();
            return (answer, steps, root.TryGetProperty("missing", out var m) && Cut(m.GetString(), LongestStep) is { Length: > 0 } missing ? missing : null);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new AiException("Die Antwort der KI war nicht lesbar. Ein neuer Versuch kann helfen.", reply.CostUsd, ex);
        }

        static string Cut(string? text, int most) => text?.Trim() is not { } t ? "" : t.Length <= most ? t : t[..most] + " …";
    }

    /// <summary>Eurobeträge, die so weder in den Daten noch in der Frage stehen. Die KI hat sie gerechnet oder erfunden; die App kann das nicht unterscheiden und sagt es dazu.</summary>
    public static IReadOnlyList<string> Unproven(IEnumerable<string> answer, string known)
    {
        var numbers = Number().Matches(known).Select(m => ValueOf(m.Value)).ToHashSet();
        return [.. answer.SelectMany(a => Amount().Matches(a)).Select(m => m.Groups["n"].Value).Where(n => !numbers.Contains(ValueOf(n))).DistinctBy(ValueOf).Select(n => n + " €")];
    }

    private static decimal ValueOf(string number) => decimal.Parse(number.Replace(".", "", StringComparison.Ordinal).Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture);

    private const string Digits = @"(?:\d{1,3}(?:\.\d{3})+|\d{1,15})(?:,\d{1,2})?";

    [GeneratedRegex(@"(?<![\d.,])" + Digits + @"(?!\d)")]
    private static partial Regex Number();

    [GeneratedRegex(@"(?<![\d.,])(?<n>" + Digits + @")\s*(?:€|Euro\b|EUR\b)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Amount();
}
