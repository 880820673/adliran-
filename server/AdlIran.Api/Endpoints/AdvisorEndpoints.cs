using AdlIran.Api.Extensions;
using AdlIran.Application.Contracts;
using AdlIran.Application.Services;

namespace AdlIran.Api.Endpoints;

public static class AdvisorEndpoints
{
    public static void MapAdvisorEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/advisor").RequireAuthorization().WithTags("Advisor");

        group.MapPost("/chat", async (
                AdvisorChatRequest request,
                HttpContext context,
                AdvisorService advisor,
                CancellationToken cancellationToken) =>
                Results.Ok(await advisor.ChatAsync(request, context.User.GetUserId(), cancellationToken)));

        group.MapGet("/state", async (
                HttpContext context,
                AdvisorService advisor,
                CancellationToken cancellationToken) =>
                Results.Ok(await advisor.GetStateAsync(context.User.GetUserId(), cancellationToken)));

        group.MapPost("/pay", async (
                AdvisorPayRequest? request,
                HttpContext context,
                AdvisorService advisor,
                CancellationToken cancellationToken) =>
                Results.Ok(await advisor.StartPaidSessionAsync(
                    context.User.GetUserId(),
                    request?.PaymentMethod,
                    cancellationToken)));

        group.MapPost("/sessions/{id:guid}/reopen", async (
                Guid id,
                HttpContext context,
                AdvisorService advisor,
                CancellationToken cancellationToken) =>
                Results.Ok(await advisor.ReopenSessionAsync(
                    id,
                    context.User.GetUserId(),
                    cancellationToken)));

        group.MapPut("/sessions/{id:guid}/draft", async (
                Guid id,
                AdvisorDraftRequest request,
                HttpContext context,
                AdvisorService advisor,
                CancellationToken cancellationToken) =>
                Results.Ok(await advisor.SaveDraftAsync(id, request, context.User.GetUserId(), cancellationToken)));

        group.MapPost("/sessions/{id:guid}/chat", async (
                Guid id,
                AdvisorIntakeChatRequest request,
                HttpContext context,
                AdvisorService advisor,
                CancellationToken cancellationToken) =>
                Results.Ok(await advisor.IntakeChatAsync(
                    id,
                    request,
                    context.User.GetUserId(),
                    context.User.Identity?.Name,
                    cancellationToken)));

        group.MapPost("/analyze", async (
                AdvisorAnalyzeRequest request,
                HttpContext context,
                AdvisorService advisor,
                CancellationToken cancellationToken) =>
                Results.Ok(await advisor.AnalyzeAsync(
                    context.User.GetUserId(),
                    context.User.Identity?.Name,
                    request,
                    cancellationToken)));
    }
}