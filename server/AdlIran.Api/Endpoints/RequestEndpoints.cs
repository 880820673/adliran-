using AdlIran.Api.Contracts;
using AdlIran.Api.Data;
using AdlIran.Api.Domain;
using AdlIran.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AdlIran.Api.Endpoints;

public static class RequestEndpoints
{
    public static void MapRequestEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/requests").RequireAuthorization().WithTags("Requests");

        group.MapGet("", async (HttpContext context, AppDbContext db) =>
        {
            var userId = context.User.GetUserId();
            var query = db.Requests
                .Include(r => r.User)
                .Include(r => r.Office)
                .Include(r => r.RequestContacts).ThenInclude(rc => rc.Contact)
                .Include(r => r.Attachments).ThenInclude(a => a.Attachment)
                .Include(r => r.Tickets)
                .AsQueryable();

            if (!context.User.IsManager())
            {
                query = query.Where(r => r.UserId == userId);
            }

            var requests = await query.OrderByDescending(r => r.UpdatedAt).ToListAsync();
            return Results.Ok(requests.Select(r => r.ToSummary()));
        });

        group.MapGet("/{id:guid}", async (Guid id, HttpContext context, AppDbContext db) =>
        {
            var request = await LoadDetail(db, id);
            if (request is null)
            {
                return Results.NotFound();
            }

            if (request.UserId != context.User.GetUserId() && !context.User.IsManager())
            {
                return Results.Forbid();
            }

            return Results.Ok(request.ToDetail());
        });

        group.MapPost("", async (CreateRequestDto request, HttpContext context, AppDbContext db) =>
        {
            var userId = context.User.GetUserId();
            var entity = new Request
            {
                UserId = userId,
                Kind = request.Kind,
                ApplicantType = request.ApplicantType,
                OfficeCode = request.OfficeCode,
                PowerOfAttorneyUrl = request.PowerOfAttorneyUrl,
                RepresentativeDocUrl = request.RepresentativeDocUrl,
                Amount = AmountFor(request.Kind),
                CurrentStep = 2,
                Status = RequestStatus.Draft,
                TrackingCode = await GenerateTrackingCode(db)
            };

            entity.Events.Add(new RequestEvent
            {
                RequestId = entity.Id,
                Title = $"ثبت {Labels.Kind(entity.Kind)}",
                Description = $"درخواست با نوع درخواست‌کننده «{Labels.Applicant(entity.ApplicantType)}» ایجاد شد.",
                Actor = context.User.Identity?.Name
            });

            db.Requests.Add(entity);
            await db.SaveChangesAsync();

            var detail = await LoadDetail(db, entity.Id);
            return Results.Ok(detail!.ToDetail());
        });

        group.MapPut("/{id:guid}/contacts", async (Guid id, SaveContactsDto request, HttpContext context, AppDbContext db) =>
        {
            var userId = context.User.GetUserId();
            var entity = await db.Requests
                .Include(r => r.RequestContacts)
                .FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId);

            if (entity is null)
            {
                return Results.NotFound();
            }

            if (entity.Status != RequestStatus.Draft && entity.Status != RequestStatus.NeedsRevision)
            {
                return Results.BadRequest(new { message = "این درخواست دیگر قابل ویرایش نیست." });
            }

            var validIds = await db.Contacts
                .Where(c => c.UserId == userId && request.ContactIds.Contains(c.Id))
                .Select(c => c.Id)
                .ToListAsync();

            if (validIds.Count != request.ContactIds.Distinct().Count())
            {
                return Results.BadRequest(new { message = "یکی از مخاطبین انتخاب‌شده معتبر نیست." });
            }

            db.RequestContacts.RemoveRange(entity.RequestContacts);
            entity.RequestContacts.Clear();
            foreach (var contactId in validIds.Distinct())
            {
                db.RequestContacts.Add(new RequestContact { RequestId = entity.Id, ContactId = contactId });
            }

            entity.CurrentStep = Math.Max(entity.CurrentStep, 3);
            entity.UpdatedAt = DateTime.UtcNow;
            db.RequestEvents.Add(new RequestEvent
            {
                RequestId = entity.Id,
                Title = "ثبت مخاطبین",
                Description = $"{validIds.Count} مخاطب برای این درخواست ثبت شد.",
                Actor = context.User.Identity?.Name
            });

            await db.SaveChangesAsync();
            var detail = await LoadDetail(db, entity.Id);
            return Results.Ok(detail!.ToDetail());
        });

        group.MapPut("/{id:guid}/content", async (Guid id, SaveContentDto request, HttpContext context, AppDbContext db) =>
        {
            var userId = context.User.GetUserId();
            var entity = await db.Requests
                .Include(r => r.Attachments)
                .FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId);

            if (entity is null)
            {
                return Results.NotFound();
            }

            if (entity.Status != RequestStatus.Draft && entity.Status != RequestStatus.NeedsRevision)
            {
                return Results.BadRequest(new { message = "این درخواست دیگر قابل ویرایش نیست." });
            }

            if (string.IsNullOrWhiteSpace(request.Subject) || string.IsNullOrWhiteSpace(request.Content))
            {
                return Results.BadRequest(new { message = "موضوع و محتوای درخواست الزامی است." });
            }

            var attachments = await db.Attachments
                .Where(a => a.UserId == userId && request.AttachmentIds.Contains(a.Id))
                .ToListAsync();

            entity.Subject = request.Subject.Trim();
            entity.Content = request.Content.Trim();
            entity.CurrentStep = Math.Max(entity.CurrentStep, 4);
            entity.UpdatedAt = DateTime.UtcNow;

            db.RequestAttachments.RemoveRange(entity.Attachments);
            entity.Attachments.Clear();
            foreach (var attachment in attachments)
            {
                db.RequestAttachments.Add(new RequestAttachment { RequestId = entity.Id, AttachmentId = attachment.Id });
            }

            db.RequestEvents.Add(new RequestEvent
            {
                RequestId = entity.Id,
                Title = "ثبت موضوع و محتوا",
                Description = $"موضوع «{entity.Subject}» ثبت شد.",
                Actor = context.User.Identity?.Name
            });

            await db.SaveChangesAsync();
            var detail = await LoadDetail(db, entity.Id);
            return Results.Ok(detail!.ToDetail());
        });

        group.MapPost("/{id:guid}/pay", async (Guid id, HttpContext context, AppDbContext db) =>
        {
            var userId = context.User.GetUserId();
            var entity = await db.Requests
                .Include(r => r.RequestContacts)
                .Include(r => r.Attachments)
                .FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId);

            if (entity is null)
            {
                return Results.NotFound();
            }

            if (!entity.IsPaid && entity.Status != RequestStatus.Draft && entity.Status != RequestStatus.AwaitingPayment)
            {
                return Results.BadRequest(new { message = "این درخواست در وضعیت قابل پرداخت نیست." });
            }

            if (entity.RequestContacts.Count == 0)
            {
                return Results.BadRequest(new { message = "حداقل یک مخاطب برای درخواست ثبت کنید." });
            }

            if (string.IsNullOrWhiteSpace(entity.Subject) || string.IsNullOrWhiteSpace(entity.Content))
            {
                return Results.BadRequest(new { message = "موضوع و محتوای درخواست را تکمیل کنید." });
            }

            entity.IsPaid = true;
            entity.PaidAt = DateTime.UtcNow;
            entity.SubmittedAt ??= DateTime.UtcNow;
            entity.Status = RequestStatus.AwaitingOffice;
            entity.CurrentStep = 2;
            entity.UpdatedAt = DateTime.UtcNow;

            db.RequestEvents.Add(new RequestEvent
            {
                RequestId = entity.Id,
                Title = "پرداخت هزینه خدمات",
                Description = $"مبلغ {entity.Amount:N0} تومان پرداخت و درخواست به کارتابل دفتر ارسال شد.",
                Actor = context.User.Identity?.Name
            });

            await db.SaveChangesAsync();
            var detail = await LoadDetail(db, entity.Id);
            return Results.Ok(detail!.ToDetail());
        });

        group.MapPost("/{id:guid}/sign", async (Guid id, HttpContext context, AppDbContext db) =>
        {
            var userId = context.User.GetUserId();
            var entity = await db.Requests.FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId);
            if (entity is null)
            {
                return Results.NotFound();
            }

            if (entity.Status != RequestStatus.AwaitingSignature)
            {
                return Results.BadRequest(new { message = "این درخواست در وضعیت امضا نیست." });
            }

            entity.Status = RequestStatus.Completed;
            entity.SignedAt = DateTime.UtcNow;
            entity.UpdatedAt = DateTime.UtcNow;
            db.RequestEvents.Add(new RequestEvent
            {
                RequestId = entity.Id,
                Title = "امضای الکترونیکی",
                Description = "سند توسط درخواست‌کننده امضا و نهایی شد.",
                Actor = context.User.Identity?.Name
            });

            await db.SaveChangesAsync();
            var detail = await LoadDetail(db, entity.Id);
            return Results.Ok(detail!.ToDetail());
        });

        group.MapPost("/{id:guid}/resubmit", async (Guid id, HttpContext context, AppDbContext db) =>
        {
            var userId = context.User.GetUserId();
            var entity = await db.Requests.FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId);
            if (entity is null)
            {
                return Results.NotFound();
            }

            if (entity.Status != RequestStatus.NeedsRevision)
            {
                return Results.BadRequest(new { message = "این درخواست در وضعیت نیازمند ویرایش نیست." });
            }

            if (string.IsNullOrWhiteSpace(entity.Subject) || string.IsNullOrWhiteSpace(entity.Content))
            {
                return Results.BadRequest(new { message = "موضوع و محتوای درخواست را تکمیل کنید." });
            }

            entity.Status = RequestStatus.Revised;
            entity.CurrentStep = 2;
            entity.UpdatedAt = DateTime.UtcNow;
            db.RequestEvents.Add(new RequestEvent
            {
                RequestId = entity.Id,
                Title = "ارسال مجدد پس از ویرایش",
                Description = "اطلاعات درخواست توسط متقاضی اصلاح و برای بازبینی مجدد به دفتر ارسال شد.",
                Actor = context.User.Identity?.Name
            });

            await db.SaveChangesAsync();
            var detail = await LoadDetail(db, entity.Id);
            return Results.Ok(detail!.ToDetail());
        });
    }

    internal static IQueryable<Request> WithDetails(this DbSet<Request> requests) =>
        requests
            .Include(r => r.User).ThenInclude(u => u!.Province)
            .Include(r => r.User).ThenInclude(u => u!.City)
            .Include(r => r.Office)
            .Include(r => r.RequestContacts).ThenInclude(rc => rc.Contact).ThenInclude(c => c!.Province)
            .Include(r => r.RequestContacts).ThenInclude(rc => rc.Contact).ThenInclude(c => c!.City)
            .Include(r => r.Attachments).ThenInclude(a => a.Attachment)
            .Include(r => r.Events)
            .Include(r => r.Tickets);

    internal static Task<Request?> LoadDetail(AppDbContext db, Guid id) =>
        db.Requests.WithDetails().FirstOrDefaultAsync(r => r.Id == id);

    private static long AmountFor(RequestKind kind) => kind switch
    {
        RequestKind.Ekharnameh => 400_000,
        RequestKind.Dadkhast => 650_000,
        RequestKind.Shekvaieh => 350_000,
        RequestKind.Layeh => 300_000,
        _ => 400_000
    };

    private static async Task<string> GenerateTrackingCode(AppDbContext db)
    {
        var random = new Random();
        for (var i = 0; i < 20; i++)
        {
            var code = $"ADL-1405-{random.Next(10000, 99999)}";
            if (!await db.Requests.AnyAsync(r => r.TrackingCode == code))
            {
                return code;
            }
        }

        return $"ADL-1405-{DateTime.UtcNow.Ticks % 100000}";
    }
}
