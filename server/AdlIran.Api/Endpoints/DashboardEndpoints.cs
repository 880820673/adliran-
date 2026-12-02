using AdlIran.Api.Extensions;
using AdlIran.Application.Services;

namespace AdlIran.Api.Endpoints;

public static class DashboardEndpoints
{
    public static void MapDashboardEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/dashboard", async (HttpContext context, DashboardService dashboard, CancellationToken cancellationToken) =>
                Results.Ok(await dashboard.GetDashboardAsync(context.User.GetUserId(), cancellationToken)))
            .RequireAuthorization()
            .WithTags("Dashboard");
    }
}
