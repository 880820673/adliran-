using AdlIran.Application.Services;

namespace AdlIran.Api.Endpoints;

public static class UserEndpoints
{
    public static void MapUserEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/users").WithTags("Users").RequireAuthorization();

        group.MapGet("/lookup", async (string nationalCode, UserDirectoryService directory, CancellationToken cancellationToken) =>
            Results.Ok(await directory.LookupByNationalCodeAsync(nationalCode, cancellationToken)));
    }
}
