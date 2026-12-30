using AdlIran.Application.Contracts;
using AdlIran.Application.Services;

namespace AdlIran.Api.Endpoints;

public static class AdvisorEndpoints
{
    public static void MapAdvisorEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/advisor/chat", async (
                AdvisorChatRequest request,
                AdvisorService advisor,
                CancellationToken cancellationToken) =>
                Results.Ok(await advisor.ChatAsync(request, cancellationToken)))
            .RequireAuthorization()
            .WithTags("Advisor");
    }
}
