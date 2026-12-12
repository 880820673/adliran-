using AdlIran.Api.Extensions;
using AdlIran.Application.Contracts;
using AdlIran.Application.Services;

namespace AdlIran.Api.Endpoints;

public static class CartableEndpoints
{
    public static void MapCartableEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/cartable").RequireAuthorization().WithTags("Cartable");

        group.MapGet("", async (HttpContext context, CartableService cartable, CancellationToken cancellationToken) =>
            Results.Ok(await cartable.GetCartableAsync(context.User.IsManager(), context.User.GetUserId(), cancellationToken)));

        group.MapPost("/{id:guid}/review", async (Guid id, ReviewDto request, HttpContext context, CartableService cartable, CancellationToken cancellationToken) =>
            Results.Ok(await cartable.ReviewAsync(
                id,
                request,
                context.User.IsManager(),
                context.User.GetUserId(),
                context.User.Identity?.Name,
                cancellationToken)));
    }
}
