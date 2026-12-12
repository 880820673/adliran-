using AdlIran.Api.Extensions;
using AdlIran.Application.Contracts;
using AdlIran.Application.Services;

namespace AdlIran.Api.Endpoints;

public static class OfficeEndpoints
{
    public static void MapOfficeEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/office").RequireAuthorization().WithTags("Office");

        app.MapGroup("/api/offices").RequireAuthorization().WithTags("Offices")
            .MapGet("/active", async (OfficeService office, CancellationToken cancellationToken) =>
                Results.Ok(await office.GetActiveOfficesAsync(cancellationToken)));

        group.MapGet("/summary", async (HttpContext context, OfficeService office, CancellationToken cancellationToken) =>
            Results.Ok(await office.GetSummaryAsync(context.User.IsManager(), context.User.GetUserId(), cancellationToken)));

        group.MapGet("/requests", async (
            HttpContext context,
            OfficeService office,
            CancellationToken cancellationToken,
            string scope = "mine",
            string? search = null,
            string? kind = null,
            string? status = null,
            string assignee = "me") =>
            Results.Ok(await office.GetRequestsAsync(
                context.User.IsManager(),
                context.User.GetUserId(),
                scope,
                search,
                kind,
                status,
                assignee,
                cancellationToken)));

        group.MapGet("/requests/{id:guid}", async (Guid id, HttpContext context, OfficeService office, CancellationToken cancellationToken) =>
            Results.Ok(await office.GetRequestAsync(id, context.User.IsManager(), context.User.GetUserId(), cancellationToken)));

        group.MapPost("/requests/{id:guid}/claim", async (Guid id, HttpContext context, OfficeService office, CancellationToken cancellationToken) =>
            Results.Ok(await office.ClaimAsync(
                id,
                context.User.IsManager(),
                context.User.GetUserId(),
                context.User.Identity?.Name,
                cancellationToken)));

        group.MapPost("/requests/{id:guid}/revision", async (Guid id, RevisionDto request, HttpContext context, OfficeService office, CancellationToken cancellationToken) =>
            Results.Ok(await office.RequestRevisionAsync(
                id,
                request,
                context.User.IsManager(),
                context.User.GetUserId(),
                context.User.Identity?.Name,
                cancellationToken)));

        group.MapPost("/requests/{id:guid}/reject", async (Guid id, RejectDto request, HttpContext context, OfficeService office, CancellationToken cancellationToken) =>
            Results.Ok(await office.RejectAsync(
                id,
                request,
                context.User.IsManager(),
                context.User.GetUserId(),
                context.User.Identity?.Name,
                cancellationToken)));

        group.MapPost("/requests/{id:guid}/confirm-payment", async (Guid id, HttpContext context, OfficeService office, CancellationToken cancellationToken) =>
            Results.Ok(await office.ConfirmPaymentAsync(
                id,
                context.User.IsManager(),
                context.User.GetUserId(),
                context.User.Identity?.Name,
                cancellationToken)));

        group.MapPost("/requests/{id:guid}/court-fee-code", async (Guid id, CourtFeePaymentCodeDto request, HttpContext context, OfficeService office, CancellationToken cancellationToken) =>
            Results.Ok(await office.SetCourtFeePaymentCodeAsync(
                id,
                request.Code,
                context.User.IsManager(),
                context.User.GetUserId(),
                context.User.Identity?.Name,
                cancellationToken)));

        group.MapPost("/requests/{id:guid}/confirm-court-fee", async (Guid id, HttpContext context, OfficeService office, CancellationToken cancellationToken) =>
            Results.Ok(await office.ConfirmCourtFeeAsync(
                id,
                context.User.IsManager(),
                context.User.GetUserId(),
                context.User.Identity?.Name,
                cancellationToken)));

        group.MapPost("/requests/{id:guid}/confirm-signature", async (Guid id, ConfirmSignatureDto request, HttpContext context, OfficeService office, CancellationToken cancellationToken) =>
            Results.Ok(await office.ConfirmSignatureAsync(
                id,
                request.SignatureId,
                request.Code,
                request.FinalDocumentUrl,
                request.FinalDocumentName,
                request.FinalDocumentCode,
                context.User.IsManager(),
                context.User.GetUserId(),
                context.User.Identity?.Name,
                cancellationToken)));

        group.MapPost("/requests/{id:guid}/archive", async (Guid id, HttpContext context, OfficeService office, CancellationToken cancellationToken) =>
            Results.Ok(await office.ArchiveAsync(
                id,
                context.User.IsManager(),
                context.User.GetUserId(),
                context.User.Identity?.Name,
                cancellationToken)));

        group.MapGet("/tickets/categories", (OfficeService office) =>
            Results.Ok(office.GetTicketCategories()));

        group.MapGet("/tickets", async (
            HttpContext context,
            OfficeService office,
            CancellationToken cancellationToken,
            string? search = null,
            string? status = null,
            string? category = null) =>
            Results.Ok(await office.GetTicketsAsync(
                context.User.IsManager(),
                context.User.GetUserId(),
                search,
                status,
                category,
                cancellationToken)));

        group.MapGet("/tickets/by-request/{requestId:guid}", async (Guid requestId, HttpContext context, OfficeService office, CancellationToken cancellationToken) =>
            Results.Ok(await office.GetTicketsByRequestAsync(
                requestId,
                context.User.IsManager(),
                context.User.GetUserId(),
                cancellationToken)));

        group.MapGet("/tickets/{id:guid}", async (Guid id, HttpContext context, OfficeService office, CancellationToken cancellationToken) =>
            Results.Ok(await office.GetTicketAsync(
                id,
                context.User.IsManager(),
                context.User.GetUserId(),
                cancellationToken)));

        group.MapPost("/tickets", async (CreateTicketDto request, HttpContext context, OfficeService office, CancellationToken cancellationToken) =>
            Results.Ok(await office.CreateTicketAsync(
                request,
                context.User.IsManager(),
                context.User.GetUserId(),
                context.User.Identity?.Name,
                cancellationToken)));

        group.MapPost("/tickets/{id:guid}/messages", async (Guid id, TicketMessageInputDto request, HttpContext context, OfficeService office, CancellationToken cancellationToken) =>
            Results.Ok(await office.AddTicketMessageAsync(
                id,
                request,
                context.User.IsManager(),
                context.User.GetUserId(),
                context.User.Identity?.Name,
                cancellationToken)));

        group.MapPost("/tickets/{id:guid}/start", async (Guid id, HttpContext context, OfficeService office, CancellationToken cancellationToken) =>
            Results.Ok(await office.StartTicketAsync(
                id,
                context.User.IsManager(),
                context.User.GetUserId(),
                cancellationToken)));

        group.MapPost("/tickets/{id:guid}/close", async (Guid id, CloseTicketDto request, HttpContext context, OfficeService office, CancellationToken cancellationToken) =>
            Results.Ok(await office.CloseTicketAsync(
                id,
                request,
                context.User.IsManager(),
                context.User.GetUserId(),
                cancellationToken)));

        group.MapGet("/reports", async (HttpContext context, OfficeService office, CancellationToken cancellationToken) =>
            Results.Ok(await office.GetReportAsync(context.User.IsManager(), context.User.GetUserId(), cancellationToken)));

        group.MapGet("/performance", async (HttpContext context, OfficeService office, CancellationToken cancellationToken) =>
            Results.Ok(await office.GetPerformanceAsync(context.User.IsManager(), context.User.GetUserId(), cancellationToken)));

        group.MapGet("/account", async (HttpContext context, OfficeService office, CancellationToken cancellationToken) =>
            Results.Ok(await office.GetAccountAsync(context.User.IsManager(), context.User.GetUserId(), cancellationToken)));
    }
}
