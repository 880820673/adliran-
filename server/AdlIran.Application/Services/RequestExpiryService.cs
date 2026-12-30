using AdlIran.Application.Abstractions;
using AdlIran.Application.Common;
using AdlIran.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AdlIran.Application.Services;

/// <summary>
/// درخواست‌هایی که مهلت دفتر برای آن‌ها پایان یافته اما هنوز در وضعیت «پذیرفته‌شده توسط دفتر» مانده‌اند را
/// به استخر عمومی بازمی‌گرداند تا دفاتر دیگر بتوانند آن‌ها را بردارند.
/// </summary>
public class RequestExpiryService(
    IApplicationDbContext db,
    BaleNotificationService notifications,
    ILogger<RequestExpiryService> logger)
{
    public async Task<int> ExpireOverdueAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;

        var candidates = await db.Requests
            .AsNoTracking()
            .Where(r => r.Status == RequestStatus.AcceptedByOffice &&
                        r.OfficeId != null &&
                        r.DueAt != null &&
                        r.DueAt <= now)
            .Select(r => new
            {
                r.Id,
                r.TrackingCode,
                OfficeName = r.TargetOffice != null
                    ? (r.TargetOffice.FirstName + " " + r.TargetOffice.LastName).Trim()
                    : null
            })
            .ToListAsync(cancellationToken);

        if (candidates.Count == 0)
        {
            return 0;
        }

        var expired = new List<(Guid Id, string TrackingCode, string? OfficeName)>();

        foreach (var candidate in candidates)
        {
            // به‌روزرسانی شرطی تا اگر دفتر هم‌زمان درخواست را بررسی یا رد کرده بود، وضعیت جدید بازنویسی نشود.
            var affected = await db.Requests
                .Where(r => r.Id == candidate.Id &&
                            r.Status == RequestStatus.AcceptedByOffice &&
                            r.OfficeId != null &&
                            r.DueAt != null &&
                            r.DueAt <= now)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(r => r.Status, RequestStatus.AwaitingOffice)
                    .SetProperty(r => r.OfficeId, (Guid?)null)
                    .SetProperty(r => r.TargetOfficeId, (Guid?)null)
                    .SetProperty(r => r.AcceptedAt, (DateTime?)null)
                    .SetProperty(r => r.DueAt, (DateTime?)null)
                    .SetProperty(r => r.ReturnedFromOfficeName, candidate.OfficeName)
                    .SetProperty(r => r.UpdatedAt, now), cancellationToken);

            if (affected == 0)
            {
                continue;
            }

            var officeLabel = string.IsNullOrWhiteSpace(candidate.OfficeName)
                ? "دفتر قضایی"
                : $"دفتر «{candidate.OfficeName}»";

            db.RequestEvents.Add(new RequestEvent
            {
                RequestId = candidate.Id,
                Title = "بازگشت درخواست به استخر عمومی",
                Description = $"مهلت تعیین‌شده {officeLabel} برای بررسی درخواست به پایان رسید و درخواست به‌طور خودکار به استخر عمومی بازگشت.",
                Actor = "سامانه"
            });

            expired.Add((candidate.Id, candidate.TrackingCode, candidate.OfficeName));
        }

        if (expired.Count == 0)
        {
            return 0;
        }

        await db.SaveChangesAsync(cancellationToken);

        foreach (var item in expired)
        {
            var officeLabel = string.IsNullOrWhiteSpace(item.OfficeName)
                ? "دفتر قضایی"
                : $"دفتر «{item.OfficeName}»";

            await notifications.NotifyCitizenRequestStatusAsync(
                item.Id,
                Labels.Status(RequestStatus.AwaitingOffice),
                $"مهلت تعیین‌شده {officeLabel} برای بررسی درخواست به پایان رسید و درخواست شما به استخر عمومی دفاتر قضایی بازگشت.",
                cancellationToken);
        }

        logger.LogInformation("Returned {Count} overdue office request(s) to the public pool.", expired.Count);
        return expired.Count;
    }
}
