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
        entity.DueAt ??= DateTime.UtcNow.AddHours(48);

        if (request.Approve)
        {
            entity.SakhaTrackingCode = sakhaCode;
            entity.CourtFeePaymentCode = paymentCode;
            entity.DraftDocumentUrl = draftUrl;
            entity.DraftDocumentName = draftName;
            entity.Status = RequestStatus.AwaitingCourtFee;
            entity.CurrentStep = 7;
            db.RequestEvents.Add(new RequestEvent
            {
                RequestId = entity.Id,
                Title = "تأیید در دفتر قضایی",
                Description = string.IsNullOrWhiteSpace(request.Note)
                    ? $"اطلاعات در سخا ثبت و پیش‌نویس آماده شد؛ کد پیگیری سخا: {sakhaCode}. درخواست برای پرداخت هزینه دادرسی آماده است."
                    : request.Note,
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
        await notifications.NotifyCitizenRequestStatusAsync(
            entity.Id,
            Labels.Status(entity.Status),
            request.Note,
            cancellationToken);

        var detail = await db.LoadDetailAsync(id, cancellationToken);
        return detail!.ToDetail();
    }
}
