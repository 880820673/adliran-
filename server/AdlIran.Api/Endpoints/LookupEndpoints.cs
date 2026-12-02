using AdlIran.Application.Services;

namespace AdlIran.Api.Endpoints;

public static class LookupEndpoints
{
    public static void MapLookupEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/lookups", async (LookupService lookups, CancellationToken cancellationToken) =>
                Results.Ok(await lookups.GetLookupsAsync(cancellationToken)))
            .WithTags("Lookups");
    }
}
