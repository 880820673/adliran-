using AdlIran.Application.Abstractions;
using AdlIran.Application.Common;
using AdlIran.Application.Contracts;
using AdlIran.Domain;
using Microsoft.EntityFrameworkCore;

namespace AdlIran.Application.Services;

public class RequestService(IApplicationDbContext db, BaleNotificationService notifications)
{
    public async Task<List<RequestSummaryDto>> GetRequestsAsync(Guid userId, bool isManager, CancellationToken cancellationToken = default)
    {
        var query = db.Requests
            .Include(r => r.User)
            .Include(r => r.Office)
            .Include(r => r.RequestContacts).ThenInclude(rc => rc.Contact)
            .Include(r => r.Attachments).ThenInclude(a => a.Attachment)
            .Include(r => r.Tickets)
            .AsQueryable();

        if (!isManager)
        {
            query = query.Where(r => r.UserId == userId);
        }

        var requests = await query.OrderByDescending(r => r.UpdatedAt).ToListAsync(cancellationToken);
        return requests.Select(r => r.ToSummary()).ToList();
    }

    public async Task<RequestDetailDto> GetRequestAsync(Guid id, Guid userId, bool isManager, CancellationToken cancellationToken = default)
    {
        var request = await db.LoadDetailAsync(id, cancellationToken);
        if (request is null)
        {
            throw AppErrors.NotFound();
        }

        if (request.UserId != userId && !isManager)
        {
            throw AppErrors.Forbidden();
        }

        return request.ToDetail();
    }

    public async Task<RequestDetailDto> CreateRequestAsync(CreateRequestDto request, Guid userId, string? actorName, CancellationToken cancellationToken = default)
    {
        if (request.ApplicantType == ApplicantType.Lawyer && string.IsNullOrWhiteSpace(request.PowerOfAttorneyUrl))
        {
            throw AppErrors.BadRequest("برای درخواست به‌عنوان وکیل، بارگذاری تصویر وکالت‌نامه الزامی است.");
        }

        if (request.ApplicantType == ApplicantType.Representative && string.IsNullOrWhiteSpace(request.RepresentativeDocUrl))
        {
            throw AppErrors.BadRequest("برای درخواست به‌عنوان نماینده، بارگذاری فایل نمایندگی الزامی است.");
        }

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
            TrackingCode = await GenerateTrackingCodeAsync(cancellationToken)
        };

        entity.Events.Add(new RequestEvent
        {
            RequestId = entity.Id,
            Title = $"ثبت {Labels.Kind(entity.Kind)}",
            Description = $"درخواست با نوع درخواست‌کننده «{Labels.Applicant(entity.ApplicantType)}» ایجاد شد.",
            Actor = actorName
        });

        db.Requests.Add(entity);
        await db.SaveChangesAsync(cancellationToken);

        return await LoadDetailAsync(entity.Id, cancellationToken);
    }

    public async Task<RequestDetailDto> SaveContactsAsync(Guid id, SaveContactsDto request, Guid userId, string? actorName, CancellationToken cancellationToken = default)
    {
        var entity = await db.Requests
            .Include(r => r.RequestContacts)
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId, cancellationToken);

        if (entity is null)
        {
            throw AppErrors.NotFound();
        }

        if (entity.Status != RequestStatus.Draft && entity.Status != RequestStatus.NeedsRevision)
        {
            throw AppErrors.BadRequest("این درخواست دیگر قابل ویرایش نیست.");
        }

        var validIds = await db.Contacts
            .Where(c => c.UserId == userId && request.ContactIds.Contains(c.Id))
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);

        if (validIds.Count != request.ContactIds.Distinct().Count())
        {
            throw AppErrors.BadRequest("یکی از مخاطبین انتخاب‌شده معتبر نیست.");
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
            Actor = actorName
        });

        await db.SaveChangesAsync(cancellationToken);
        return await LoadDetailAsync(entity.Id, cancellationToken);
    }

    public async Task<RequestDetailDto> SaveContentAsync(Guid id, SaveContentDto request, Guid userId, string? actorName, CancellationToken cancellationToken = default)
    {
        var entity = await db.Requests
            .Include(r => r.Attachments)
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId, cancellationToken);

        if (entity is null)
        {
            throw AppErrors.NotFound();
        }

        if (entity.Status != RequestStatus.Draft && entity.Status != RequestStatus.NeedsRevision)
        {
            throw AppErrors.BadRequest("این درخواست دیگر قابل ویرایش نیست.");
        }

        if (string.IsNullOrWhiteSpace(request.Subject) || string.IsNullOrWhiteSpace(request.Content))
        {
            throw AppErrors.BadRequest("موضوع و محتوای درخواست الزامی است.");
        }

        var attachments = await db.Attachments
            .Where(a => a.UserId == userId && request.AttachmentIds.Contains(a.Id))
            .ToListAsync(cancellationToken);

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
            Actor = actorName
        });

        await db.SaveChangesAsync(cancellationToken);
        return await LoadDetailAsync(entity.Id, cancellationToken);
    }

    public async Task<RequestDetailDto> PayAsync(Guid id, Guid userId, string? actorName, CancellationToken cancellationToken = default)
    {
        var entity = await db.Requests
            .Include(r => r.RequestContacts)
            .Include(r => r.Attachments)
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId, cancellationToken);

        if (entity is null)
        {
            throw AppErrors.NotFound();
        }

        if (!entity.IsPaid && entity.Status != RequestStatus.Draft && entity.Status != RequestStatus.AwaitingPayment)
        {
            throw AppErrors.BadRequest("این درخواست در وضعیت قابل پرداخت نیست.");
        }

        if (entity.RequestContacts.Count == 0)
        {
            throw AppErrors.BadRequest("حداقل یک مخاطب برای درخواست ثبت کنید.");
        }

        if (string.IsNullOrWhiteSpace(entity.Subject) || string.IsNullOrWhiteSpace(entity.Content))
        {
            throw AppErrors.BadRequest("موضوع و محتوای درخواست را تکمیل کنید.");
        }

        entity.IsPaid = true;
        entity.PaidAt = DateTime.UtcNow;
        entity.SubmittedAt ??= DateTime.UtcNow;
        entity.Status = RequestStatus.AwaitingOffice;
        entity.CurrentStep = 6;
        entity.UpdatedAt = DateTime.UtcNow;

        db.RequestEvents.Add(new RequestEvent
        {
            RequestId = entity.Id,
            Title = "پرداخت هزینه خدمات",
            Description = $"مبلغ {entity.Amount:N0} تومان پرداخت و درخواست به دفاتر قضایی ارسال شد.",
            Actor = actorName
        });

        await db.SaveChangesAsync(cancellationToken);
        await notifications.NotifyCitizenRequestStatusAsync(
            entity.Id,
            Labels.Status(RequestStatus.AwaitingOffice),
            null,
            cancellationToken);
        return await LoadDetailAsync(entity.Id, cancellationToken);
    }

    public async Task<RequestDetailDto> PayCourtFeeAsync(Guid id, Guid userId, string? actorName, CancellationToken cancellationToken = default)
    {
        var entity = await db.Requests.FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId, cancellationToken);

        if (entity is null)
        {
            throw AppErrors.NotFound();
        }

        if (entity.Status != RequestStatus.AwaitingCourtFee)
        {
            throw AppErrors.BadRequest("این درخواست در وضعیت پرداخت هزینه دادرسی نیست.");
        }

        entity.Status = RequestStatus.AwaitingSignature;
        entity.CurrentStep = 8;
        entity.UpdatedAt = DateTime.UtcNow;

        db.RequestEvents.Add(new RequestEvent
        {
            RequestId = entity.Id,
            Title = "پرداخت هزینه دادرسی",
            Description = $"مبلغ {CourtFees.For(entity.Kind):N0} تومان بابت هزینه دادرسی پرداخت شد و سند آماده امضاست.",
            Actor = actorName
        });

        await db.SaveChangesAsync(cancellationToken);
        await notifications.NotifyCitizenRequestStatusAsync(
            entity.Id,
            Labels.Status(RequestStatus.AwaitingSignature),
            null,
            cancellationToken);
        return await LoadDetailAsync(entity.Id, cancellationToken);
    }

    public async Task<RequestDetailDto> SignAsync(Guid id, Guid userId, string? actorName, CancellationToken cancellationToken = default)
    {
        var entity = await db.Requests.FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId, cancellationToken);
        if (entity is null)
        {
            throw AppErrors.NotFound();
        }

        if (entity.Status != RequestStatus.AwaitingSignature && entity.Status != RequestStatus.PaymentConfirmed)
        {
            throw AppErrors.BadRequest("این درخواست در وضعیت امضا نیست.");
        }

        entity.Status = RequestStatus.Completed;
        entity.SignedAt = DateTime.UtcNow;
        entity.UpdatedAt = DateTime.UtcNow;
        db.RequestEvents.Add(new RequestEvent
        {
            RequestId = entity.Id,
            Title = "امضای الکترونیکی",
            Description = "سند توسط درخواست‌کننده امضا و نهایی شد.",
            Actor = actorName
        });

        await db.SaveChangesAsync(cancellationToken);
        await notifications.NotifyCitizenRequestStatusAsync(
            entity.Id,
            Labels.Status(RequestStatus.Completed),
            null,
            cancellationToken);
        return await LoadDetailAsync(entity.Id, cancellationToken);
    }

    public async Task<RequestDetailDto> ResubmitAsync(Guid id, Guid userId, string? actorName, CancellationToken cancellationToken = default)
    {
        var entity = await db.Requests.FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId, cancellationToken);
        if (entity is null)
        {
            throw AppErrors.NotFound();
        }

        if (entity.Status != RequestStatus.NeedsRevision)
        {
            throw AppErrors.BadRequest("این درخواست در وضعیت نیازمند ویرایش نیست.");
        }

        if (string.IsNullOrWhiteSpace(entity.Subject) || string.IsNullOrWhiteSpace(entity.Content))
        {
            throw AppErrors.BadRequest("موضوع و محتوای درخواست را تکمیل کنید.");
        }

        entity.Status = RequestStatus.Revised;
        entity.CurrentStep = 6;
        entity.UpdatedAt = DateTime.UtcNow;
        db.RequestEvents.Add(new RequestEvent
        {
            RequestId = entity.Id,
            Title = "ارسال مجدد پس از ویرایش",
            Description = "اطلاعات درخواست توسط متقاضی اصلاح و برای بازبینی مجدد به دفتر ارسال شد.",
            Actor = actorName
        });

        await db.SaveChangesAsync(cancellationToken);
        await notifications.NotifyCitizenRequestStatusAsync(
            entity.Id,
            Labels.Status(RequestStatus.Revised),
            null,
            cancellationToken);
        return await LoadDetailAsync(entity.Id, cancellationToken);
    }

    private async Task<RequestDetailDto> LoadDetailAsync(Guid id, CancellationToken cancellationToken)
    {
        var detail = await db.LoadDetailAsync(id, cancellationToken);
        return detail!.ToDetail();
    }

    public async Task<RequestDetailDto> AddTicketMessageAsync(
        Guid requestId,
        Guid ticketId,
        CitizenTicketMessageDto input,
        Guid userId,
        string? actorName,
        CancellationToken cancellationToken = default)
    {
        var request = await db.Requests.FirstOrDefaultAsync(r => r.Id == requestId, cancellationToken);
        if (request is null)
        {
            throw AppErrors.NotFound();
        }

        if (request.UserId != userId)
        {
            throw AppErrors.Forbidden();
        }

        var ticket = await db.OfficeTickets
            .FirstOrDefaultAsync(t => t.Id == ticketId && t.RequestId == requestId, cancellationToken);
        if (ticket is null)
        {
            throw AppErrors.NotFound();
        }

        if (ticket.Status == TicketStatus.Closed)
        {
            throw AppErrors.BadRequest("این تیکت بسته شده است و امکان ارسال پیام ندارد.");
        }

        var body = input.Body?.Trim() ?? string.Empty;
        var attachmentIds = input.AttachmentIds?.Distinct().ToList() ?? [];
        if (body.Length == 0 && attachmentIds.Count == 0)
        {
            throw AppErrors.BadRequest("متن پیام یا حداقل یک فایل را وارد کنید.");
        }

        var attachments = attachmentIds.Count == 0
            ? new List<Attachment>()
            : await db.Attachments
                .Where(a => a.UserId == userId && attachmentIds.Contains(a.Id))
                .ToListAsync(cancellationToken);

        if (attachments.Count != attachmentIds.Count)
        {
            throw AppErrors.BadRequest("برخی از فایل‌های انتخاب‌شده معتبر نیستند.");
        }

        var message = new TicketMessage
        {
            TicketId = ticket.Id,
            Author = TicketAuthor.Citizen,
            AuthorId = userId,
            AuthorName = actorName ?? "درخواست‌دهنده",
            Body = body,
            CreatedAt = DateTime.UtcNow
        };

        db.TicketMessages.Add(message);
        foreach (var attachment in attachments)
        {
            db.TicketMessageAttachments.Add(new TicketMessageAttachment
            {
                TicketMessageId = message.Id,
                AttachmentId = attachment.Id
            });
        }

        if (ticket.Status == TicketStatus.Answered)
        {
            ticket.Status = TicketStatus.InProgress;
        }

        ticket.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(cancellationToken);
        await notifications.NotifyOfficeTicketReplyAsync(ticket.Id, body, cancellationToken);
        return await LoadDetailAsync(requestId, cancellationToken);
    }

    private static long AmountFor(RequestKind kind) => kind switch
    {
        RequestKind.Ekharnameh => 400_000,
        RequestKind.Dadkhast => 650_000,
        RequestKind.Shekvaieh => 350_000,
        RequestKind.Layeh => 300_000,
        _ => 400_000
    };

    private async Task<string> GenerateTrackingCodeAsync(CancellationToken cancellationToken)
    {
        var random = new Random();
        for (var i = 0; i < 20; i++)
        {
            var code = $"ADL-1405-{random.Next(10000, 99999)}";
            if (!await db.Requests.AnyAsync(r => r.TrackingCode == code, cancellationToken))
            {
                return code;
            }
        }

        return $"ADL-1405-{DateTime.UtcNow.Ticks % 100000}";
    }
}
