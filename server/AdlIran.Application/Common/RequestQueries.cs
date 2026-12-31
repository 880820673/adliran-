using AdlIran.Application.Abstractions;
using AdlIran.Domain;
using Microsoft.EntityFrameworkCore;

namespace AdlIran.Application.Common;

public static class RequestQueries
{
    public static IQueryable<Request> WithSummaryDetails(this IApplicationDbContext db) =>
        db.Requests
            .Include(r => r.User)
            .Include(r => r.Office)
            .Include(r => r.RequestContacts).ThenInclude(rc => rc.Contact)
            .Include(r => r.Attachments).ThenInclude(a => a.Attachment)
            .Include(r => r.Tickets);

    public static IQueryable<Request> WithDetails(this IApplicationDbContext db) =>
        db.Requests
            .Include(r => r.User).ThenInclude(u => u!.Province)
            .Include(r => r.User).ThenInclude(u => u!.City)
            .Include(r => r.Office)
            .Include(r => r.TargetOffice)
            .Include(r => r.RequestContacts).ThenInclude(rc => rc.Contact).ThenInclude(c => c!.Province)
            .Include(r => r.RequestContacts).ThenInclude(rc => rc.Contact).ThenInclude(c => c!.City)
            .Include(r => r.Attachments).ThenInclude(a => a.Attachment)
            .Include(r => r.Events)
            .Include(r => r.CaseInfo).ThenInclude(c => c!.Province)
            .Include(r => r.CaseInfo).ThenInclude(c => c!.City)
            .Include(r => r.CaseInfo).ThenInclude(c => c!.PoliceProvince)
            .Include(r => r.CaseInfo).ThenInclude(c => c!.PoliceCity)
            .Include(r => r.Parties).ThenInclude(p => p.Province)
            .Include(r => r.Parties).ThenInclude(p => p.City)
            .Include(r => r.Agents).ThenInclude(a => a.Plaintiffs)
            .Include(r => r.Claims).ThenInclude(c => c.Documents)
            .Include(r => r.ComplaintSubjects).ThenInclude(c => c.Province)
            .Include(r => r.ComplaintSubjects).ThenInclude(c => c.City)
            .Include(r => r.Signatures)
            .Include(r => r.Tickets).ThenInclude(t => t.Messages).ThenInclude(m => m.Attachments).ThenInclude(a => a.Attachment)
            .Include(r => r.Tickets).ThenInclude(t => t.Office);

    public static Task<Request?> LoadDetailAsync(this IApplicationDbContext db, Guid id, CancellationToken cancellationToken = default) =>
        db.WithDetails().FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
}
