using AdlIran.Application.Abstractions;
using AdlIran.Application.Common;
using AdlIran.Application.Contracts;
using AdlIran.Domain;
using Microsoft.EntityFrameworkCore;

namespace AdlIran.Application.Services;

public class DashboardService(IApplicationDbContext db)
{
    public async Task<DashboardDto> GetDashboardAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await db.Users
            .Include(u => u.Province)
            .Include(u => u.City)
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null)
        {
            throw AppErrors.NotFound();
        }

        var requests = await db.Requests
            .Where(r => r.UserId == userId)
            .Include(r => r.User)
            .Include(r => r.Office)
            .Include(r => r.RequestContacts).ThenInclude(rc => rc.Contact)
            .Include(r => r.Attachments).ThenInclude(a => a.Attachment)
            .Include(r => r.Tickets)
            .OrderByDescending(r => r.UpdatedAt)
            .ToListAsync(cancellationToken);

        var summaries = requests.Select(r => r.ToSummary()).ToList();

        var active = summaries.FirstOrDefault(s =>
            s.Status != nameof(RequestStatus.Completed) && s.Status != nameof(RequestStatus.Rejected));

        var contacts = (await db.Contacts
                .Where(c => c.UserId == userId)
                .Include(c => c.Province)
                .Include(c => c.City)
                .OrderByDescending(c => c.CreatedAt)
                .Take(4)
                .ToListAsync(cancellationToken))
            .Select(c => c.ToDto())
            .ToList();

        return new DashboardDto(
            user.ToDto(),
            active,
            summaries,
            contacts,
            summaries.Count,
            summaries.Count(s => s.Status == nameof(RequestStatus.Completed)),
            summaries.Count(s => s.Status != nameof(RequestStatus.Completed) && s.Status != nameof(RequestStatus.Rejected)),
            user.WalletBalance);
    }
}
