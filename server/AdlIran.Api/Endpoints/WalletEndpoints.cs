using AdlIran.Api.Extensions;
using AdlIran.Application.Contracts;
using AdlIran.Application.Services;

namespace AdlIran.Api.Endpoints;

public static class WalletEndpoints
{
    public static void MapWalletEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/wallet").RequireAuthorization().WithTags("Wallet");

        group.MapGet("", async (
                HttpContext context,
                WalletService wallet,
                CancellationToken cancellationToken) =>
                Results.Ok(await wallet.GetAsync(context.User.GetUserId(), cancellationToken)));

        group.MapPost("/top-up", async (
                WalletTopUpRequest request,
                HttpContext context,
                WalletService wallet,
                CancellationToken cancellationToken) =>
                Results.Ok(await wallet.TopUpAsync(context.User.GetUserId(), request.Amount, cancellationToken)));
    }
}