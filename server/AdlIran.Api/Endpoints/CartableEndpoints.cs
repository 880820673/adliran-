using AdlIran.Api.Contracts;
using AdlIran.Api.Data;
using AdlIran.Api.Domain;
using AdlIran.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AdlIran.Api.Endpoints;

public static class CartableEndpoints
{
    public static void MapCartableEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/cartable").RequireAuthorization().WithTags("Cartable");

        group.MapGet("", async (HttpContext context, AppDbContext db) =>
        {
            if (!context.User.IsManager())
            {
                return Results.Forbid();
            }

            var requests = await db.Requests
                .Where(r => r.Status == RequestStatus.AwaitingOffice)
                .Include(r => r.User)
                .Include(r => r.Office)
                .Include(r => r.RequestContacts).ThenInclude(rc => rc.Contact)
                .Include(r => r.Attachments).ThenInclude(a => a.Attachment)
                .Include(r => r.Tickets)
                .OrderBy(r => r.SubmittedAt)
                .ToListAsync();

            return Results.Ok(requests.Select(r => r.ToSummary()));
        });

        group.MapPost("/{id:guid}/review", async (Guid id, ReviewDto request, HttpContext context, AppDbContext db) =>
        {
            if (!context.User.IsManager())
            {
                return Results.Forbid();
            }

            var entity = await db.Requests.FirstOrDefaultAsync(r => r.Id == id);
            if (entity is null)
            {
                return Results.NotFound();
            }

            if (entity.Status != RequestStatus.AwaitingOffice
                && entity.Status != RequestStatus.AcceptedByOffice
                && entity.Status != RequestStatus.Revised)
            {
                return Results.BadRequest(new { message = "این درخواست در کارتابل بررسی قرار ندارد." });
            }

            entity.ReviewedAt = DateTime.UtcNow;
            entity.UpdatedAt = DateTime.UtcNow;
            entity.ReviewNote = request.Note;
            entity.OfficeId ??= context.User.GetUserId();
            entity.AcceptedAt ??= DateTime.UtcNow;
            entity.DueAt ??= DateTime.UtcNow.AddHours(48);

            if (request.Approve)
            {
                entity.Status = RequestStatus.AwaitingSignature;
                entity.CurrentStep = 4;
                db.RequestEvents.Add(new RequestEvent
                {
                    RequestId = entity.Id,
                    Title = "تأیید در دفتر قضایی",
                    Description = string.IsNullOrWhiteSpace(request.Note) ? "درخواست توسط مدیر دفتر تأیید شد." : request.Note,
                    Actor = context.User.Identity?.Name
                });
            }
            else
            {
                entity.Status = RequestStatus.Rejected;
                db.RequestEvents.Add(new RequestEvent
                {
                    RequestId = entity.Id,
                    Title = "رد درخواست در دفتر قضایی",
                    Description = string.IsNullOrWhiteSpace(request.Note) ? "درخواست توسط مدیر دفتر رد شد." : request.Note,
                    Actor = context.User.Identity?.Name
                });
            }

            await db.SaveChangesAsync();
            var detail = await RequestEndpoints.LoadDetail(db, id);
            return Results.Ok(detail!.ToDetail());
        });
    }
}
