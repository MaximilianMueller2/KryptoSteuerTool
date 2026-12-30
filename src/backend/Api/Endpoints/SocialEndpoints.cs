using KryptoSteuer.Application.Social;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Api.Endpoints;

public sealed record AddSocialAccountRequest(SocialPlatform Platform, string? Handle);
public sealed record SocialSettingsRequest(int DailyPosts);

public static class SocialEndpoints
{
    public static void MapSocialEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/social").WithTags("Beiträge von X, Telegram und amtlichen Quellen");
        group.MapGet("", async (SocialService social, CancellationToken cancellationToken) => Results.Ok(await social.GetAsync(cancellationToken)))
            .WithName("Social").WithSummary("Gespeicherte Beiträge, Konten und Verbrauch; der Schlüssel wird nie ausgeliefert").Produces<SocialView>();
        group.MapPost("/refresh", async (SocialService social, CancellationToken cancellationToken) => Results.Ok(await social.RefreshAsync(cancellationToken)))
            .WithName("RefreshSocial").WithSummary("Neue Beiträge holen: Telegram höchstens alle 5 Minuten, amtliche Quellen alle 10, X alle 30 Minuten und bis zur Tagesgrenze, das kostet Geld").Produces<SocialView>();
        group.MapPut("/key", (SaveKeyRequest request, SocialService social, CancellationToken cancellationToken) => Try(async () =>
            {
                if (request.Clean() is not { } key) return "Der Schlüssel enthält Leerzeichen oder ungültige Zeichen.";
                await social.SaveKeyAsync(key, cancellationToken);
                return null;
            }))
            .WithName("SaveSocialKey").WithSummary("Bearer Token bei X prüfen und verschlüsselt speichern").Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status400BadRequest);
        group.MapDelete("/key", async (SocialService social, CancellationToken cancellationToken) =>
            {
                await social.DeleteKeyAsync(cancellationToken);
                return Results.NoContent();
            })
            .WithName("DeleteSocialKey").WithSummary("Schlüssel löschen; Beiträge verschwinden nach 30 Tagen").Produces(StatusCodes.Status204NoContent);
        group.MapPut("/settings", (SocialSettingsRequest request, SocialService social, CancellationToken cancellationToken) => Try(async () =>
            {
                if (!SocialService.DailyChoices.Contains(request.DailyPosts)) return "Diese Tagesgrenze gibt es nicht.";
                await social.SetDailyPostsAsync(request.DailyPosts, cancellationToken);
                return null;
            }))
            .WithName("SaveSocialSettings").WithSummary("Höchstzahl gelesener Beiträge je Tag").Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status400BadRequest);
        group.MapPost("/accounts", (AddSocialAccountRequest request, SocialService social, CancellationToken cancellationToken) => Try(() => social.AddAsync(request.Platform, request.Handle, cancellationToken)))
            .WithName("AddSocialAccount").WithSummary("Konto auf X, Kanal auf Telegram oder amtliche Quelle hinzufügen").Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status400BadRequest);
        group.MapDelete("/accounts/{platform}/{handle}", async (SocialPlatform platform, string handle, SocialService social, CancellationToken cancellationToken) =>
                await social.RemoveAsync(platform, handle, cancellationToken) ? Results.NoContent() : Results.NotFound())
            .WithName("RemoveSocialAccount").WithSummary("Konto samt Beiträgen entfernen").Produces(StatusCodes.Status204NoContent).Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> Try(Func<Task<string?>> action)
    {
        string? problem;
        try
        {
            problem = await action();
        }
        catch (SocialException ex)
        {
            problem = ex.Message;
        }

        return problem is null ? Results.NoContent() : Results.Problem(problem, statusCode: StatusCodes.Status400BadRequest);
    }
}
