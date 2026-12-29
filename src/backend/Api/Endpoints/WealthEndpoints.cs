using KryptoSteuer.Api.Exchanges;
using KryptoSteuer.Api.Wealth;
using KryptoSteuer.Application.Accounts;
using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Api.Endpoints;

/// <param name="ValuedOn">Tag, für den der Wert gilt; ohne Angabe heute.</param>
public sealed record SavePossessionRequest(string? Name, WealthClass Class, decimal ValueEur, DateOnly? ValuedOn = null, Guid? AccountId = null)
{
    /// <summary>Edelmetall nach Gewicht; <see cref="ValueEur"/> zählt dann nicht.</summary>
    public MetalWeight? Metal { get; init; }
    /// <summary>Kredit mit fester Monatsrate; <see cref="ValueEur"/> ist die Restschuld am <see cref="ValuedOn"/>.</summary>
    public SaveLoanRequest? Loan { get; init; }
}

/// <param name="Rate">Sollzins in Prozent im Jahr.</param>
/// <param name="Payment">Rate je Monat, Zins und Tilgung zusammen.</param>
public sealed record SaveLoanRequest(decimal Rate, decimal Payment);

public sealed record SaveQuoteRequest(decimal EurPrice);

public static class WealthEndpoints
{
    private const decimal MaxValue = 1_000_000_000_000m;
    private const int MaxSymbols = 300;

    public static IEndpointRouteBuilder MapWealthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/wealth").WithTags("Cockpit");

        group.MapGet("", async (WealthService wealth, CancellationToken cancellationToken) => Results.Ok(await wealth.GetAsync(cancellationToken)))
            .WithName("Wealth").WithSummary("Alle Besitztümer mit aktuellem Wert; hält den heutigen Stand fest").Produces<WealthView>();

        group.MapGet("/depot", async (WealthService wealth, CancellationToken cancellationToken) => await wealth.DepotAsync(cancellationToken) is { } depot ? Results.Ok(depot) : Results.NoContent())
            .WithName("WealthDepot").WithSummary("Blick durch die Fonds: Firmen, Länder und Branchen über alle Wertpapiere zusammen; 204 ohne Wertpapiere")
            .Produces<DepotView>().Produces(StatusCodes.Status204NoContent);

        group.MapGet("/history", async (WealthService wealth, CancellationToken cancellationToken) =>
                await wealth.HistoryAsync(cancellationToken) is { } history ? Results.Ok(history) : Results.NoContent())
            .WithName("WealthHistory").WithSummary("Wert und Gewinn je Tag seit der ersten Buchung; der erste Aufruf holt fehlende Tageskurse und dauert länger")
            .Produces<WealthHistory>().Produces(StatusCodes.Status204NoContent);

        group.MapGet("/cash-flow", async (WealthService wealth, CancellationToken cancellationToken) => await wealth.CashFlowAsync(cancellationToken) is { } flow ? Results.Ok(flow) : Results.NoContent())
            .WithName("WealthCashFlow").WithSummary("Einnahmen, Ausgaben, Erträge, Kosten und Einzahlungen je Monat; eigene Überweisungen zählen nicht, 204 ohne Buchungen")
            .Produces<CashFlowView>().Produces(StatusCodes.Status204NoContent);

        // Kurse allein, damit die offene Seite im Sekundentakt mitläuft, ohne Kontostände und Steuerlogik neu zu laden.
        app.MapGet("/api/prices/live", async (string symbols, ILivePriceSource prices, CancellationToken cancellationToken) =>
            {
                var wanted = symbols.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxSymbols).ToList();
                var list = await prices.GetAsync(wanted, cancellationToken);
                return Results.Ok(new LivePriceList(list.AtUtc, wanted.Where(w => list.Of(w) is not null).ToDictionary(w => w.ToUpperInvariant(), w => list.Of(w)!.Value)));
            })
            .WithTags("Kurse").WithName("LivePrices").WithSummary("Aktuelle Euro-Kurse dieser Coins (nur Anzeige); Coins ohne Kurs fehlen in der Antwort").Produces<LivePriceList>();

        group.MapPost("/possessions", (SavePossessionRequest request, IWealthStore store, IAccountRepository accounts, TimeProvider clock, CancellationToken cancellationToken) =>
                SaveAsync(Guid.NewGuid(), request, store, accounts, clock, cancellationToken))
            .WithName("AddPossession").WithSummary("Eigenen Besitz oder Schuld eintragen").Produces<Possession>().ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapPut("/possessions/{id:guid}", async (
                Guid id, SavePossessionRequest request, IWealthStore store, IAccountRepository accounts, TimeProvider clock, CancellationToken cancellationToken) =>
                (await store.ListAsync(cancellationToken)).Any(p => p.Id == id)
                    ? await SaveAsync(id, request, store, accounts, clock, cancellationToken)
                    : Results.NotFound())
            .WithName("UpdatePossession").WithSummary("Eintrag ändern, z. B. den Wert").Produces<Possession>().Produces(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapDelete("/possessions/{id:guid}", async (Guid id, IWealthStore store, CancellationToken cancellationToken) =>
                await store.DeleteAsync(id, cancellationToken) ? Results.NoContent() : Results.NotFound())
            .WithName("DeletePossession").WithSummary("Eintrag löschen; der Verlauf bleibt").Produces(StatusCodes.Status204NoContent).Produces(StatusCodes.Status404NotFound);

        group.MapPut("/quotes/{assetId:guid}", async (Guid assetId, SaveQuoteRequest request, WealthService wealth, CancellationToken cancellationToken) =>
                request.EurPrice is <= 0 or > MaxValue ? Problem("Der Kurs muss größer als 0 sein.")
                : await wealth.SaveQuoteAsync(assetId, request.EurPrice, cancellationToken) ? Results.NoContent() : Results.NotFound())
            .WithName("SaveQuote").WithSummary("Heutigen Kurs eines Wertpapiers eintragen (nur Anzeige, nie für die Steuer)")
            .Produces(StatusCodes.Status204NoContent).Produces(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status400BadRequest);
        return app;
    }

    private static async Task<IResult> SaveAsync(
        Guid id, SavePossessionRequest r, IWealthStore store, IAccountRepository accounts, TimeProvider clock, CancellationToken cancellationToken)
    {
        var today = KryptoSteuer.TaxEngine.Time.BerlinTime.DateOf(clock.GetUtcNow());
        if (string.IsNullOrWhiteSpace(r.Name) || r.Name.Trim().Length > 200) return Problem("Bitte einen Namen angeben (höchstens 200 Zeichen).");
        if (!Enum.IsDefined(r.Class)) return Problem("Unbekannter Bereich.");
        if (r.ValueEur is < 0 or > MaxValue) return Problem("Der Wert darf nicht negativ sein. Schulden trägst du als eigenen Bereich ein.");
        if (r.ValuedOn > today) return Problem("Der Tag des Werts liegt in der Zukunft.");
        if (r.AccountId is { } account && !(await accounts.ListAsync(cancellationToken)).Any(a => a.Id == account)) return Problem("Das Konto gibt es nicht.");
        if (r.Metal is { } m)
        {
            if (r.Class != WealthClass.Metals) return Problem("Ein Gewicht passt nur zu Edelmetallen.");
            if (!Enum.IsDefined(m.Kind) || !Enum.IsDefined(m.Unit)) return Problem("Unbekanntes Edelmetall oder unbekannte Einheit.");
            if (m.Weight is <= 0 or > 1_000_000m) return Problem("Das Gewicht muss größer als 0 sein.");
            if (m.Fineness is <= 0 or > 1000m) return Problem("Der Feingehalt liegt zwischen 1 und 1000, zum Beispiel 999,9 oder 585.");
        }

        if (r.Loan is { } l)
        {
            if (r.Class != WealthClass.Debt) return Problem("Eine Rate passt nur zu Schulden.");
            if (r.ValueEur == 0) return Problem("Bitte die Restschuld angeben.");
            if (l.Rate is < 0 or > 50m) return Problem("Der Zins liegt zwischen 0 und 50 Prozent im Jahr.");
            if (!LoanPlan.Repays(r.ValueEur, l.Rate, l.Payment)) return Problem("Diese Rate deckt nicht einmal die Zinsen, der Kredit würde nie fertig.");
        }

        var possession = new Possession
        {
            Id = id, Name = r.Name.Trim(), Class = r.Class, ValueEur = r.Metal is null ? r.ValueEur : 0m, ValuedOn = r.ValuedOn ?? today, AccountId = r.AccountId,
            Metal = r.Metal?.Kind, Weight = r.Metal?.Weight, Unit = r.Metal?.Unit, Fineness = r.Metal?.Fineness, LoanRate = r.Loan?.Rate, LoanPayment = r.Loan?.Payment,
        };
        await store.SaveAsync(possession, cancellationToken);
        return Results.Ok(possession);
    }

    private static IResult Problem(string detail) => Results.Problem(detail: detail, statusCode: StatusCodes.Status400BadRequest);
}
