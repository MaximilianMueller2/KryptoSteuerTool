using KryptoSteuer.Api.Finance;
using KryptoSteuer.Application.Finance;
using KryptoSteuer.Application.Finance.Advice;
using KryptoSteuer.Application.TaxReturns;

namespace KryptoSteuer.Api.Endpoints;

/// <param name="Category">Ohne Angabe gilt wieder, was die App selbst erkennt.</param>
/// <param name="All">Für alle Zahlungen bei diesem Händler, auch künftige.</param>
/// <param name="Name">Eigener Name statt der Schreibweise der Bank; leer nimmt ihn zurück.</param>
public sealed record AssignCategoryRequest(string? PaymentId, PaymentCategory? Category, bool All, string? Name = null, bool Same = false);

/// <param name="Id">Art und Kennung, zum Beispiel <c>regular:NETFLIX</c>.</param>
public sealed record DismissRequest(string? Id, bool Dismissed);

/// <param name="Income">Netto im Monat; ohne Angabe gelten die gemessenen Einnahmen.</param>
public sealed record SavePlanRequest(decimal? Income, int? ReserveMonths);

/// <param name="AccountId">Bankkonto, auf dem das Einkommen ankommt; ohne Angabe erkennt die App es selbst.</param>
public sealed record MainAccountRequest(Guid? AccountId);

/// <param name="Percent">Prozent des Einkommens; geht vor.</param>
/// <param name="Eur">Betrag im Monat; ohne beides gilt keine Vereinbarung.</param>
public sealed record SavingRateRequest(decimal? Percent, decimal? Eur, bool Off = false);

/// <param name="PerMonth">Euro im Monat, nach eigener Schätzung.</param>
public sealed record SaveHabitRequest(string? Name, decimal PerMonth);

/// <param name="Id">Ohne Angabe entsteht ein neues Ziel.</param>
/// <param name="AccountId">Konto, das nur für dieses Ziel da ist; dann zählt sein Stand statt <paramref name="Saved"/>.</param>
public sealed record SaveGoalRequest(Guid? Id, string? Name, decimal Target, DateOnly? By, decimal Saved, Guid? AccountId);

/// <param name="Id">Kennung des Vorschlags, zum Beispiel <c>idea:contract:NETFLIX</c>.</param>
public sealed record AcceptIdeaRequest(string? Id, bool Accepted);

/// <param name="Has">Vorhanden oder nicht; ohne Angabe gilt wieder, was die Umsätze sagen.</param>
public sealed record SaveCoverRequest(CoverKind Kind, bool? Has);

public sealed record SaveReviewRequest(ReviewSpan Span, bool Done);

/// <param name="Agreed">Ausdrückliche Zustimmung; ohne sie bleibt alles aus.</param>
/// <param name="Terms">Fassung des Textes, den der Nutzer gelesen hat.</param>
public sealed record AiConsentRequest(string? Provider, int Terms, bool Agreed);

/// <param name="Mark">Kennzeichen des angezeigten Textes aus <c>/api/finance/ai/input</c>.</param>
public sealed record AskMoneyRequest(string? Question, string? Mark);

/// <param name="Mark">Kennzeichen des angezeigten Textes aus <c>/api/finance/ai/shops</c>.</param>
public sealed record SortShopsRequest(string? Mark);

public static class FinanceEndpoints
{
    public static IEndpointRouteBuilder MapFinanceEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/finance").WithTags("Finanzplan");

        group.MapGet("/spending", async (FinanceService finance, CancellationToken cancellationToken) => await finance.SpendingAsync(cancellationToken) is { } view ? Results.Ok(view) : Results.NoContent())
            .WithName("Spending").WithSummary("Zahlungen des Alltags mit Kategorie, je Monat zusammengefasst; 204 ohne Zahlungen").Produces<SpendingView>().Produces(StatusCodes.Status204NoContent);

        group.MapPut("/categories", async (AssignCategoryRequest request, FinanceService finance, CancellationToken cancellationToken) =>
            {
                if (string.IsNullOrWhiteSpace(request.PaymentId)) return Problem("Bitte eine Zahlung angeben.");
                if (request.Category is { } c && !Enum.IsDefined(c)) return Problem("Unbekannte Kategorie.");
                if (request.Name?.Length > 60) return Problem("Der Name darf höchstens 60 Zeichen haben.");
                try
                {
                    return await finance.AssignAsync(request.PaymentId, request.Category, request.All, request.Same, request.Name?.Trim(), cancellationToken) ? Results.NoContent() : Results.NotFound();
                }
                catch (TaxReturnException e)
                {
                    return Results.Problem(e.Message, statusCode: StatusCodes.Status409Conflict);
                }
            })
            .WithName("AssignCategory").WithSummary("Kategorie einer Zahlung oder aller Zahlungen bei einem Händler festlegen").Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPut("/dismissed", async (DismissRequest request, FinanceService finance, CancellationToken cancellationToken) =>
            {
                if (request.Id is not { Length: > 0 and <= 300 } id || !Kinds.Any(k => id.StartsWith(k, StringComparison.Ordinal))) return Problem("Unbekannter Hinweis.");
                try
                {
                    await finance.DismissAsync(id, request.Dismissed, cancellationToken);
                    return Results.NoContent();
                }
                catch (TaxReturnException e)
                {
                    return Results.Problem(e.Message, statusCode: StatusCodes.Status409Conflict);
                }
            })
            .WithName("DismissHint").WithSummary("Einen Hinweis des Finanzplans dauerhaft ausblenden oder wieder zeigen").Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/plan", async (PlanService plan, CancellationToken cancellationToken) => await plan.GetAsync(cancellationToken) is { } view ? Results.Ok(view) : Results.NoContent())
            .WithName("FinancePlan").WithSummary("Freies Geld im Monat, Reserve und Ziele; 204, solange keine Bankumsätze da sind").Produces<BudgetView>().Produces(StatusCodes.Status204NoContent);

        group.MapPut("/plan", (SavePlanRequest request, PlanService plan, CancellationToken cancellationToken) => SaveAsync(
                request.Income is <= 0 or > Largest ? "Bitte ein Einkommen über 0 € angeben." : request.ReserveMonths is < 0 or > 24 ? "Die Reserve kann 0 bis 24 Monate umfassen." : null,
                async () => { await plan.SaveAsync(request.Income, request.ReserveMonths, cancellationToken); return null; }))
            .WithName("SaveFinancePlan").WithSummary("Eigenes Einkommen und gewünschte Reserve festlegen").Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPut("/main-account", (MainAccountRequest request, PlanService plan, CancellationToken cancellationToken) => SaveAsync(null, () => plan.SaveMainAsync(request.AccountId, cancellationToken)))
            .WithName("SaveMainAccount").WithSummary("Hauptkonto festlegen, von dem aus gespart wird").Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPut("/saving-rate", (SavingRateRequest request, PlanService plan, CancellationToken cancellationToken) => SaveAsync(
                request.Percent is < 1 or > 90 ? "Bitte 1 bis 90 Prozent angeben." : request.Eur is <= 0 or > Largest ? "Bitte einen Betrag über 0 € angeben." : null,
                async () => { await plan.SaveRateAsync(request.Percent, request.Eur, request.Off, cancellationToken); return null; }))
            .WithName("SaveSavingRate").WithSummary("Sparrate vereinbaren, als Prozentsatz oder Betrag im Monat").Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/habits", (SaveHabitRequest request, PlanService plan, CancellationToken cancellationToken) => SaveAsync(
                request.Name?.Trim() is not { Length: > 0 and <= 60 } ? "Bitte einen Namen mit höchstens 60 Zeichen angeben." : request.PerMonth is < 1 or > 100_000 ? "Bitte einen Betrag ab 1 € im Monat angeben." : null,
                () => plan.SaveHabitAsync(request.Name!.Trim(), request.PerMonth, cancellationToken)))
            .WithName("SaveHabit").WithSummary("Gewohnheit angeben, die in keiner Zahlung einzeln steht").Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status409Conflict);

        group.MapDelete("/habits/{id:guid}", (Guid id, PlanService plan, CancellationToken cancellationToken) => SaveAsync(null, async () => { await plan.DeleteHabitAsync(id, cancellationToken); return null; }))
            .WithName("DeleteHabit").WithSummary("Eigene Angabe zu einer Gewohnheit löschen").Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPut("/goals", (SaveGoalRequest request, PlanService plan, CancellationToken cancellationToken) => SaveAsync(
                request.Name?.Trim() is not { Length: > 0 and <= 80 } ? "Bitte einen Namen mit höchstens 80 Zeichen angeben." : request.Target is <= 0 or > Largest ? "Bitte einen Betrag über 0 € angeben."
                    : request.Saved is < 0 or > Largest ? "Bitte angeben, wie viel schon da ist, mindestens 0 €." : request.By is { Year: < 2000 or > 2200 } ? "Bitte einen gültigen Termin angeben." : null,
                () => plan.SaveGoalAsync(request.Id, request.Name!.Trim(), request.Target, request.By, request.Saved, request.AccountId, cancellationToken)))
            .WithName("SaveGoal").WithSummary("Sparziel anlegen oder ändern").Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status409Conflict);

        group.MapDelete("/goals/{id:guid}", async (Guid id, PlanService plan, CancellationToken cancellationToken) => await SaveAsync(null, async () => { await plan.DeleteGoalAsync(id, cancellationToken); return null; }))
            .WithName("DeleteGoal").WithSummary("Sparziel löschen").Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/hints", async (HintService hints, CancellationToken cancellationToken) => await hints.GetAsync(cancellationToken))
            .WithName("FinanceHints").WithSummary("Freies Geld, letzter voller Monat und höchstens drei Hinweise, das Dringendste zuerst").Produces<HintsView>();

        group.MapGet("/ideas", async (IdeaService ideas, CancellationToken cancellationToken) => await ideas.GetAsync(cancellationToken))
            .WithName("Ideas").WithSummary("Was Geld bringt, aus eigenen Zahlen, und was Umgesetztes gebracht hat").Produces<IdeasView>();

        group.MapPut("/accepted", (AcceptIdeaRequest request, IdeaService ideas, CancellationToken cancellationToken) => SaveAsync(
                request.Id is { Length: > 0 and <= 300 } ? null : "Unbekannter Vorschlag.", () => ideas.AcceptAsync(request.Id!, request.Accepted, cancellationToken)))
            .WithName("AcceptIdea").WithSummary("Einen Vorschlag umsetzen und ab heute messen oder das zurücknehmen").Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status409Conflict);
        MapAdvice(group.MapGroup("/advice"));
        MapAi(group.MapGroup("/ai"));
        return app;
    }

    /// <summary>Fahrplan, Bilanz, Versicherungen und Prüftermine. Alle Angaben sind freiwillig.</summary>
    private static void MapAdvice(RouteGroupBuilder group)
    {
        group.MapGet("", async (AdviceService advice, CancellationToken cancellationToken) => await advice.GetAsync(cancellationToken) is { } view ? Results.Ok(view) : Results.NoContent())
            .WithName("Advice").WithSummary("Fahrplan, Vermögensbilanz, Versicherungen und Prüftermine; 204 ohne Bankumsätze").Produces<AdviceView>().Produces(StatusCodes.Status204NoContent);
        group.MapPut("/covers", (SaveCoverRequest request, AdviceService advice, CancellationToken cancellationToken) => SaveAsync(
                Enum.IsDefined(request.Kind) ? null : "Unbekannte Versicherung.", async () => { await advice.SaveCoverAsync(request.Kind, request.Has, cancellationToken); return null; }))
            .WithName("SaveCover").WithSummary("Angeben, ob eine Versicherung vorhanden ist").Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status409Conflict);
        group.MapPut("/reviews", (SaveReviewRequest request, AdviceService advice, CancellationToken cancellationToken) => SaveAsync(
                Enum.IsDefined(request.Span) ? null : "Unbekannter Abschnitt.", async () => { await advice.SaveReviewAsync(request.Span, request.Done, cancellationToken); return null; }))
            .WithName("SaveReview").WithSummary("Den Blick auf Monat, Vierteljahr oder Jahr als erledigt merken oder das zurücknehmen").Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status409Conflict);
    }

    /// <summary>Fragen an die KI: ausgeschaltet, bis der Nutzer einwilligt.</summary>
    private static void MapAi(RouteGroupBuilder group)
    {
        group.MapGet("", async (MoneyAiService ai, CancellationToken cancellationToken) => Results.Ok(await ai.GetAsync(cancellationToken)))
            .WithName("MoneyAi").WithSummary("Einwilligung, Anbieter und gespeicherte Antworten; sendet nichts").Produces<MoneyAiView>();
        group.MapGet("/input", async (MoneyAiService ai, CancellationToken cancellationToken) => await ai.InputAsync(cancellationToken) is { } input ? Results.Ok(input) : Results.NoContent())
            .WithName("MoneyAiInput").WithSummary("Genauer Text, der an die KI ginge, auf dem eigenen Rechner erstellt; sendet nichts. 204 ohne Bankumsätze").Produces<MoneyAiInput>().Produces(StatusCodes.Status204NoContent);
        group.MapPut("/consent", (AiConsentRequest request, MoneyAiService ai, CancellationToken cancellationToken) => AiAsync(async () =>
                request.Agreed ? await ai.AgreeAsync(request.Provider, request.Terms, cancellationToken) : new(MoneyAiObstacle.Invalid, "Ohne deine Zustimmung bleibt die Funktion aus."), Results.NoContent()))
            .WithName("GiveAiConsent").WithSummary("Ausdrücklich einwilligen, gerundete eigene Finanzdaten an einen Anbieter zu senden").Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status409Conflict);
        group.MapDelete("/consent", (MoneyAiService ai, CancellationToken cancellationToken) => AiAsync(async () => { await ai.RevokeAsync(cancellationToken); return null; }, Results.NoContent()))
            .WithName("RevokeAiConsent").WithSummary("Einwilligung widerrufen; danach sendet die App nichts mehr").Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status409Conflict);
        group.MapPost("/questions", (AskMoneyRequest request, MoneyAiService ai, CancellationToken cancellationToken) => AiAsync(() => ai.AskAsync(request.Question, request.Mark, cancellationToken), Results.Accepted()))
            .WithName("AskMoneyAi").WithSummary("Eine Frage im Hintergrund stellen; nur mit Einwilligung, kostet Geld beim Anbieter").Produces(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status409Conflict);
        group.MapGet("/shops", (ShopSortService sort, CancellationToken cancellationToken) => sort.GetAsync(cancellationToken))
            .WithName("UnknownShops").WithSummary("Läden, die eine KI zuordnen könnte, und genau der Text, der hinausginge; sendet nichts").Produces<ShopSortView>();
        group.MapPost("/shops", (SortShopsRequest request, ShopSortService sort, CancellationToken cancellationToken) => AiAsync(() => sort.StartAsync(request.Mark, cancellationToken), Results.Accepted()))
            .WithName("SortShops").WithSummary("Unbekannte Läden im Hintergrund zuordnen lassen, jeden nur einmal; nur mit Einwilligung, kostet Geld beim Anbieter").Produces(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status409Conflict);
        group.MapDelete("/answers/{id:guid}", (Guid id, MoneyAiService ai, CancellationToken cancellationToken) => AiAsync(async () => { await ai.DeleteAsync(id, cancellationToken); return null; }, Results.NoContent()))
            .WithName("DeleteMoneyAnswer").WithSummary("Eine Frage samt Antwort löschen").Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status409Conflict);
        group.MapDelete("/answers", (MoneyAiService ai, CancellationToken cancellationToken) => AiAsync(async () => { await ai.DeleteAsync(null, cancellationToken); return null; }, Results.NoContent()))
            .WithName("DeleteMoneyAnswers").WithSummary("Alle Fragen und Antworten löschen").Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static async Task<IResult> AiAsync(Func<Task<MoneyAiRefusal?>> action, IResult done)
    {
        try
        {
            return await action() is { } no ? Results.Problem(no.Text, statusCode: no.Kind switch { MoneyAiObstacle.NoConsent => StatusCodes.Status403Forbidden, MoneyAiObstacle.Conflict => StatusCodes.Status409Conflict, _ => StatusCodes.Status400BadRequest }) : done;
        }
        catch (TaxReturnException e)
        {
            return Results.Problem(e.Message, statusCode: StatusCodes.Status409Conflict);
        }
    }

    private const decimal Largest = 1_000_000_000m;

    /// <param name="problem">Was an der Eingabe nicht stimmt.</param>
    /// <param name="save">Speichert oder nennt, was dagegen spricht.</param>
    private static async Task<IResult> SaveAsync(string? problem, Func<Task<string?>> save)
    {
        try
        {
            return (problem ?? await save()) is { } text ? Problem(text) : Results.NoContent();
        }
        catch (TaxReturnException e)
        {
            return Results.Problem(e.Message, statusCode: StatusCodes.Status409Conflict);
        }
    }

    private static readonly string[] Kinds = ["regular:", "raised:", "double:", "idea:", "short:", "due:", "goal:"];

    private static IResult Problem(string text) => Results.Problem(text, statusCode: StatusCodes.Status400BadRequest);
}
