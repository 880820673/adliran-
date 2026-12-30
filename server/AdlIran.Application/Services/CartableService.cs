using AdlIran.Application.Abstractions;
using AdlIran.Application.Common;
using AdlIran.Application.Contracts;
using AdlIran.Domain;
using Microsoft.EntityFrameworkCore;

namespace AdlIran.Application.Services;

public class CartableService(IApplicationDbContext db, BaleNotificationService notifications)
{
    public async Task<List<RequestSummaryDto>> GetCartableAsync(bool isManager, Guid officeId, CancellationToken cancellationToken = default)
    {
        if (!isManager)
        {
            throw AppErrors.Forbidden();
        }

        var requests = await db.Requests
            .Where(r => r.Status == RequestStatus.AwaitingOffice &&
                        (r.TargetOfficeId == null || r.TargetOfficeId == officeId))
            .Include(r => r.User)
            .Include(r => r.Office)
            .Include(r => r.RequestContacts).ThenInclude(rc => rc.Contact)
            .Include(r => r.Attachments).ThenInclude(a => a.Attachment)
            .Include(r => r.Tickets)
            .OrderBy(r => r.SubmittedAt)
            .ToListAsync(cancellationToken);

        return requests.Select(r => r.ToSummary()).ToList();
    }

    public async Task<RequestDetailDto> ReviewAsync(Guid id, ReviewDto request, bool isManager, Guid officeId, string? actorName, CancellationToken cancellationToken = default)
    {
        if (!isManager)
        {
            throw AppErrors.Forbidden();
        }

        var entity = await db.Requests.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (entity is null)
        {
            throw AppErrors.NotFound();
        }

        if (entity.Status != RequestStatus.AwaitingOffice
            && entity.Status != RequestStatus.AcceptedByOffice
            && entity.Status != RequestStatus.Revised)
        {
            throw AppErrors.BadRequest("این درخواست در کارتابل بررسی قرار ندارد.");
        }

        if (entity.OfficeId is null &&
            entity.TargetOfficeId is not null &&
            entity.TargetOfficeId != officeId)
        {
            throw AppErrors.BadRequest("این درخواست برای دفتر دیگری ارسال شده است.");
        }

        string? sakhaCode = null;
        string? paymentCode = null;
        string? draftUrl = null;
        string? draftName = null;
        if (request.Approve)
        {
            sakhaCode = request.SakhaTrackingCode?.Trim();
            paymentCode = request.CourtFeePaymentCode?.Trim();
            draftUrl = request.DraftDocumentUrl?.Trim();
            draftName = string.IsNullOrWhiteSpace(request.DraftDocumentName) ? null : request.DraftDocumentName.Trim();

            if (string.IsNullOrWhiteSpace(sakhaCode) ||
                string.IsNullOrWhiteSpace(paymentCode) ||
                string.IsNullOrWhiteSpace(draftUrl))
            {
                throw AppErrors.BadRequest("برای ارسال به پرداخت، بارگذاری فایل پیش‌نویس، کد پیگیری سخا و شناسه پرداخت الزامی است.");
            }
        }

        entity.ReviewedAt = DateTime.UtcNow;
        entity.UpdatedAt = DateTime.UtcNow;
        entity.ReviewNote = request.Note;
        entity.OfficeId ??= officeId;
        entity.AcceptedAt ??= DateTime.UtcNow;
        entity.DueAt ??= DateTime.UtcNow.Add(RequestDeadlines.For(entity.Kind, entity.IsUrgent));

        OfficeTicket? draftTicket = null;
        if (request.Approve)
        {
            entity.SakhaTrackingCode = sakhaCode;
            entity.CourtFeePaymentCode = paymentCode;
            entity.DraftDocumentUrl = draftUrl;
            entity.DraftDocumentName = draftName;
            entity.DraftApprovedAt = null;
            entity.Status = RequestStatus.AwaitingCourtFee;
            entity.CurrentStep = 7;

            var draftAttachment = request.DraftAttachmentId is Guid attachmentId
                ? await db.Attachments.FirstOrDefaultAsync(
                    a => a.Id == attachmentId && a.UserId == officeId,
                    cancellationToken)
                : await db.Attachments.FirstOrDefaultAsync(
                    a => a.Url == draftUrl && a.UserId == officeId,
                    cancellationToken);

            if (request.DraftAttachmentId is not null && draftAttachment is null)
            {
                throw AppErrors.BadRequest("فایل پیش‌نویس یافت نشد.");
            }

            var draftMessageBody =
                $"پیش‌نویس درخواست شما در سامانه سخا آماده شد.{(string.IsNullOrWhiteSpace(sakhaCode) ? string.Empty : $" کد پیگیری سخا: {sakhaCode}.")}" +
                " لطفاً فایل پیش‌نویس پیوست را بررسی کنید و پیش از پرداخت هزینه دادرسی، آن را تأیید نمایید." +
                " در صورت نیاز به اصلاح، از دکمهٔ «بازگشت به مدیر دفتر» استفاده کنید.";

            draftTicket = new OfficeTicket
            {
                Code = await GenerateTicketCodeAsync(cancellationToken),
                RequestId = entity.Id,
                OfficeId = officeId,
                CitizenId = entity.UserId,
                Category = "تکمیل مدارک و مستندات",
                Subject = "پیش‌نویس آماده‌شده در سخا",
                Description = draftMessageBody,
                Status = TicketStatus.Open,
                DueAt = DateTime.UtcNow.Add(RequestDeadlines.OfficeResponse),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            var draftMessage = new TicketMessage
            {
                TicketId = draftTicket.Id,
                Author = TicketAuthor.Office,
                AuthorId = officeId,
                AuthorName = actorName ?? "دفتر قضایی",
                Body = draftMessageBody,
                CreatedAt = DateTime.UtcNow
            };
            draftTicket.Messages.Add(draftMessage);
            if (draftAttachment is not null)
            {
                db.TicketMessageAttachments.Add(new TicketMessageAttachment
                {
                    TicketMessageId = draftMessage.Id,
                    AttachmentId = draftAttachment.Id
                });
            }
            db.OfficeTickets.Add(draftTicket);

            db.RequestEvents.Add(new RequestEvent
            {
                RequestId = entity.Id,
                Title = "تأیید در دفتر قضایی",
                Description = string.IsNullOrWhiteSpace(request.Note)
                    ? $"اطلاعات در سخا ثبت و پیش‌نویس آماده شد؛ کد پیگیری سخا: {sakhaCode}. درخواست برای پرداخت هزینه دادرسی آماده است."
                    : request.Note,
                Actor = actorName
            });
            db.RequestEvents.Add(new RequestEvent
            {
                RequestId = entity.Id,
                Title = "ارسال پیش‌نویس به شهروند",
                Description = "فایل پیش‌نویس برای بررسی و تأیید شهروند در تیکت مربوطه ارسال شد.",
                Actor = actorName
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
                Actor = actorName
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        if (draftTicket is not null)
        {
            await notifications.NotifyCitizenNewTicketAsync(draftTicket.Id, cancellationToken);
        }
        await notifications.NotifyCitizenRequestStatusAsync(
            entity.Id,
            Labels.Status(entity.Status),
            request.Note,
            cancellationToken);

        var detail = await db.LoadDetailAsync(id, cancellationToken);
        return detail!.ToDetail();
    }

    private async Task<string> GenerateTicketCodeAsync(CancellationToken cancellationToken)
    {
        var random = new Random();
        for (var i = 0; i < 20; i++)
        {
            var code = $"TK-1405-{random.Next(10000, 99999)}";
            if (!await db.OfficeTickets.AnyAsync(t => t.Code == code, cancellationToken))
            {
                return code;
            }
        }

        return $"TK-1405-{DateTime.UtcNow.Ticks % 100000}";
    }
}
