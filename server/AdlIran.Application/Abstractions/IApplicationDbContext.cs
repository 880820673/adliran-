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
    DbSet<RequestParty> RequestParties { get; }
    DbSet<RequestAgent> RequestAgents { get; }
    DbSet<RequestAgentPlaintiff> RequestAgentPlaintiffs { get; }
    DbSet<RequestClaim> RequestClaims { get; }
    DbSet<RequestClaimDocument> RequestClaimDocuments { get; }
    DbSet<ClaimSubject> ClaimSubjects { get; }
    DbSet<ClaimSubjectDocument> ClaimSubjectDocuments { get; }
    DbSet<RequestComplaintSubject> RequestComplaintSubjects { get; }
    DbSet<RequestCaseInfo> RequestCaseInfos { get; }
    DbSet<RequestSignature> RequestSignatures { get; }
    DbSet<OfficeTicket> OfficeTickets { get; }
    DbSet<TicketMessage> TicketMessages { get; }
    DbSet<TicketMessageAttachment> TicketMessageAttachments { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<BaleLinkCode> BaleLinkCodes { get; }
    DbSet<BaleLoginCode> BaleLoginCodes { get; }
    DbSet<IdentityVerification> IdentityVerifications { get; }
    DbSet<AdvisorSession> AdvisorSessions { get; }

    DbSet<AiUsageLog> AiUsageLogs { get; }

    DbSet<WalletTransaction> WalletTransactions { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
