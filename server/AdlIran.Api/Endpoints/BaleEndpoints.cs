using AdlIran.Api.Extensions;
using AdlIran.Application.Contracts;
using AdlIran.Application.Services;

namespace AdlIran.Api.Endpoints;

public static class BaleEndpoints
{
    public static void MapBaleEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/bale").WithTags("Bale");

        group.MapGet("/status", async (HttpContext context, BaleService bale, CancellationToken cancellationToken) =>
                Results.Ok(await bale.GetStatusAsync(context.User.GetUserId(), cancellationToken)))
            .RequireAuthorization();

        group.MapPost("/link-code", async (HttpContext context, BaleService bale, CancellationToken cancellationToken) =>
                Results.Ok(await bale.CreateLinkCodeAsync(context.User.GetUserId(), cancellationToken)))
            .RequireAuthorization();

        group.MapPost("/unlink", async (HttpContext context, BaleService bale, CancellationToken cancellationToken) =>
            {
                await bale.UnlinkAsync(context.User.GetUserId(), cancellationToken);
                return Results.Ok(new { linked = false });
            })
            .RequireAuthorization();

        group.MapPost("/webhook/{secret}", async (
                string secret,
                BaleUpdateDto update,
                IConfiguration configuration,
                BaleService bale,
                CancellationToken cancellationToken) =>
            {
                var expected = configuration["Bale:WebhookSecret"];
                if (string.IsNullOrWhiteSpace(expected) || !string.Equals(secret, expected, StringComparison.Ordinal))
                {
                    return Results.NotFound();
                }

                await bale.HandleUpdateAsync(update, cancellationToken);
                return Results.Ok(new { ok = true });
            })
            .AllowAnonymous();
    }
}
