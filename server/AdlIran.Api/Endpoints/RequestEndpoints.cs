using AdlIran.Api.Documents;
using AdlIran.Api.Extensions;
using AdlIran.Application.Contracts;
using AdlIran.Application.Services;

namespace AdlIran.Api.Endpoints;

public static class RequestEndpoints
{
    public static void MapRequestEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/requests").RequireAuthorization().WithTags("Requests");

        group.MapGet("", async (HttpContext context, RequestService requests, CancellationToken cancellationToken) =>
            Results.Ok(await requests.GetRequestsAsync(context.User.GetUserId(), context.User.IsManager(), cancellationToken)));

        group.MapGet("/{id:guid}", async (Guid id, HttpContext context, RequestService requests, CancellationToken cancellationToken) =>
            Results.Ok(await requests.GetRequestAsync(id, context.User.GetUserId(), context.User.IsManager(), cancellationToken)));

        group.MapGet("/{id:guid}/document.pdf", async (Guid id, HttpContext context, RequestService requests, CancellationToken cancellationToken) =>
        {
            var detail = await requests.GetRequestAsync(id, context.User.GetUserId(), context.User.IsManager(), cancellationToken);
            var pdf = RequestDocumentPdf.Build(detail);
            return Results.File(pdf, "application/pdf", $"{detail.TrackingCode}.pdf");
        });

        group.MapPost("", async (CreateRequestDto request, HttpContext context, RequestService requests, CancellationToken cancellationToken) =>
            Results.Ok(await requests.CreateRequestAsync(request, context.User.GetUserId(), context.User.Identity?.Name, cancellationToken)));

        group.MapPut("/{id:guid}/contacts", async (Guid id, SaveContactsDto request, HttpContext context, RequestService requests, CancellationToken cancellationToken) =>
            Results.Ok(await requests.SaveContactsAsync(id, request, context.User.GetUserId(), context.User.Identity?.Name, cancellationToken)));

        group.MapPut("/{id:guid}/content", async (Guid id, SaveContentDto request, HttpContext context, RequestService requests, CancellationToken cancellationToken) =>
            Results.Ok(await requests.SaveContentAsync(id, request, context.User.GetUserId(), context.User.Identity?.Name, cancellationToken)));

        group.MapPut("/{id:guid}/details", async (Guid id, SaveRequestDetailsDto request, HttpContext context, RequestService requests, CancellationToken cancellationToken) =>
            Results.Ok(await requests.SaveDetailsAsync(id, request, context.User.GetUserId(), context.User.Identity?.Name, cancellationToken)));

        group.MapPut("/{id:guid}/claims", async (Guid id, SaveClaimsDto request, HttpContext context, RequestService requests, CancellationToken cancellationToken) =>
            Results.Ok(await requests.SaveClaimsAsync(id, request, context.User.GetUserId(), cancellationToken)));

        group.MapPut("/{id:guid}/documents", async (Guid id, SaveDocumentsDto request, HttpContext context, RequestService requests, CancellationToken cancellationToken) =>
            Results.Ok(await requests.SaveDocumentsAsync(id, request, context.User.GetUserId(), context.User.Identity?.Name, cancellationToken)));

        group.MapPost("/{id:guid}/pay", async (Guid id, PayRequestDto? request, HttpContext context, RequestService requests, CancellationToken cancellationToken) =>
            Results.Ok(await requests.PayAsync(id, context.User.GetUserId(), context.User.Identity?.Name, request, cancellationToken)));

        group.MapPost("/{id:guid}/resubmit", async (Guid id, HttpContext context, RequestService requests, CancellationToken cancellationToken) =>
            Results.Ok(await requests.ResubmitAsync(id, context.User.GetUserId(), context.User.Identity?.Name, cancellationToken)));

        group.MapPost("/{id:guid}/approve-draft", async (Guid id, HttpContext context, RequestService requests, CancellationToken cancellationToken) =>
            Results.Ok(await requests.ApproveDraftAsync(id, context.User.GetUserId(), context.User.Identity?.Name, cancellationToken)));

        group.MapPost("/{id:guid}/announce-court-fee", async (Guid id, HttpContext context, RequestService requests, CancellationToken cancellationToken) =>
            Results.Ok(await requests.AnnounceCourtFeePaymentAsync(id, context.User.GetUserId(), context.User.Identity?.Name, cancellationToken)));

        group.MapPost("/{id:guid}/signature-code", async (Guid id, SubmitSignatureCodeDto request, HttpContext context, RequestService requests, CancellationToken cancellationToken) =>
            Results.Ok(await requests.SubmitSignatureCodeAsync(id, request.Code, context.User.GetUserId(), context.User.Identity?.Name, cancellationToken)));

        group.MapGet("/ticket-alerts", async (HttpContext context, RequestService requests, CancellationToken cancellationToken) =>
            Results.Ok(await requests.GetTicketAlertsAsync(context.User.GetUserId(), cancellationToken)));

        group.MapPost("/{id:guid}/tickets", async (Guid id, CreateCitizenTicketDto request, HttpContext context, RequestService requests, CancellationToken cancellationToken) =>
            Results.Ok(await requests.CreateTicketAsync(id, request, context.User.GetUserId(), context.User.Identity?.Name, cancellationToken)));

        group.MapPost("/{id:guid}/tickets/{ticketId:guid}/messages", async (Guid id, Guid ticketId, CitizenTicketMessageDto request, HttpContext context, RequestService requests, CancellationToken cancellationToken) =>
            Results.Ok(await requests.AddTicketMessageAsync(id, ticketId, request, context.User.GetUserId(), context.User.Identity?.Name, cancellationToken)));
    }
}
