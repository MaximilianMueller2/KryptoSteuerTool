using KryptoSteuer.Application.Social;

namespace KryptoSteuer.Api.Endpoints;

public sealed record AddSocialAccountRequest(string? Handle);
public sealed record SocialSettingsRequest(int DailyPosts);

public static class SocialEndpoints
{
    public static void MapSocialEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/social").WithTags("Beiträge von X");
        group.MapGet("", async (SocialService social, CancellationToken cancellationToken) => Results.Ok(await social.GetAsync(cancellationToken)))
            .WithName("Social").WithSummary("Gespeicherte Beiträge, Konten und Verbrauch; der Schlüssel wird nie ausgeliefert").Produces<SocialView>();
        group.MapPost("/refresh", async (SocialService social, CancellationToken cancellationToken) => Results.Ok(await social.RefreshAsync(cancellationToken)))
            .WithName("RefreshSocial").WithSummary("Neue Beiträge holen, höchstens alle 30 Minuten und bis zur Tagesgrenze; kostet Geld bei X").Produces<SocialView>();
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
        group.MapPost("/accounts", (AddSocialAccountRequest request, SocialService social, CancellationToken cancellationToken) => Try(() => social.AddAsync(request.Handle, cancellationToken)))
            .WithName("AddSocialAccount").WithSummary("Konto auf X hinzufügen").Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status400BadRequest);
        group.MapDelete("/accounts/{handle}", async (string handle, SocialService social, CancellationToken cancellationToken) =>
                await social.RemoveAsync(handle, cancellationToken) ? Results.NoContent() : Results.NotFound())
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
