using AdlIran.Domain;
using Microsoft.EntityFrameworkCore;

namespace AdlIran.Application.Abstractions;

/// <summary>
/// Persistence abstraction implemented by the infrastructure layer (EF Core).
/// </summary>
public interface IApplicationDbContext
{
    DbSet<User> Users { get; }
    DbSet<Province> Provinces { get; }
    DbSet<City> Cities { get; }
    DbSet<Contact> Contacts { get; }
    DbSet<Request> Requests { get; }
    DbSet<RequestContact> RequestContacts { get; }
    DbSet<Attachment> Attachments { get; }
    DbSet<RequestAttachment> RequestAttachments { get; }
    DbSet<RequestEvent> RequestEvents { get; }
    DbSet<OfficeTicket> OfficeTickets { get; }
    DbSet<TicketMessage> TicketMessages { get; }
    DbSet<TicketMessageAttachment> TicketMessageAttachments { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<BaleLinkCode> BaleLinkCodes { get; }
    DbSet<BaleLoginCode> BaleLoginCodes { get; }
    DbSet<BaleLoginRequest> BaleLoginRequests { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
