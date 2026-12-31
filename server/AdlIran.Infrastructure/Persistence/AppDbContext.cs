using AdlIran.Application.Abstractions;
using AdlIran.Domain;
using Microsoft.EntityFrameworkCore;

namespace AdlIran.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IApplicationDbContext
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Province> Provinces => Set<Province>();
    public DbSet<City> Cities => Set<City>();
    public DbSet<Contact> Contacts => Set<Contact>();
    public DbSet<Request> Requests => Set<Request>();
    public DbSet<RequestContact> RequestContacts => Set<RequestContact>();
    public DbSet<Attachment> Attachments => Set<Attachment>();
    public DbSet<RequestAttachment> RequestAttachments => Set<RequestAttachment>();
    public DbSet<RequestEvent> RequestEvents => Set<RequestEvent>();
    public DbSet<RequestParty> RequestParties => Set<RequestParty>();
    public DbSet<RequestAgent> RequestAgents => Set<RequestAgent>();
    public DbSet<RequestAgentPlaintiff> RequestAgentPlaintiffs => Set<RequestAgentPlaintiff>();
    public DbSet<RequestClaim> RequestClaims => Set<RequestClaim>();
    public DbSet<RequestClaimDocument> RequestClaimDocuments => Set<RequestClaimDocument>();
    public DbSet<ClaimSubject> ClaimSubjects => Set<ClaimSubject>();
    public DbSet<ClaimSubjectDocument> ClaimSubjectDocuments => Set<ClaimSubjectDocument>();
    public DbSet<RequestComplaintSubject> RequestComplaintSubjects => Set<RequestComplaintSubject>();
    public DbSet<RequestCaseInfo> RequestCaseInfos => Set<RequestCaseInfo>();
    public DbSet<RequestSignature> RequestSignatures => Set<RequestSignature>();
    public DbSet<OfficeTicket> OfficeTickets => Set<OfficeTicket>();
    public DbSet<TicketMessage> TicketMessages => Set<TicketMessage>();
    public DbSet<TicketMessageAttachment> TicketMessageAttachments => Set<TicketMessageAttachment>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<BaleLinkCode> BaleLinkCodes => Set<BaleLinkCode>();
    public DbSet<BaleLoginCode> BaleLoginCodes => Set<BaleLoginCode>();
    public DbSet<IdentityVerification> IdentityVerifications => Set<IdentityVerification>();
    public DbSet<AdvisorSession> AdvisorSessions => Set<AdvisorSession>();
    public DbSet<AiUsageLog> AiUsageLogs => Set<AiUsageLog>();
    public DbSet<WalletTransaction> WalletTransactions => Set<WalletTransaction>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Province>()
            .Property(p => p.Id)
            .ValueGeneratedNever();

        modelBuilder.Entity<City>()
            .Property(c => c.Id)
            .ValueGeneratedNever();

        modelBuilder.Entity<Request>()
            .HasIndex(r => r.TrackingCode)
            .IsUnique();

        modelBuilder.Entity<User>()
            .HasIndex(u => u.Mobile)
            .IsUnique();

        modelBuilder.Entity<User>()
            .HasIndex(u => u.BaleChatId)
            .IsUnique()
            .HasFilter("[BaleChatId] IS NOT NULL");

        modelBuilder.Entity<BaleLinkCode>(entity =>
        {
            entity.HasIndex(x => x.Code).IsUnique();
            entity.HasIndex(x => x.ExpiresAt);
            entity.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<BaleLoginCode>(entity =>
        {
            entity.HasIndex(x => new { x.UserId, x.CreatedAt });
            entity.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AiUsageLog>(entity =>
        {
            entity.Property(x => x.Operation).HasMaxLength(32);
            entity.Property(x => x.Model).HasMaxLength(100);
            entity.HasIndex(x => x.CreatedAt);
            entity.HasIndex(x => new { x.UserId, x.CreatedAt });
        });

        modelBuilder.Entity<AdvisorSession>(entity =>
        {
            entity.HasIndex(x => new { x.UserId, x.CreatedAt });
            entity.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<WalletTransaction>(entity =>
        {
            entity.HasIndex(x => new { x.UserId, x.CreatedAt });
            entity.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<IdentityVerification>(entity =>
        {
            entity.HasIndex(x => new { x.UserId, x.CreatedAt });
            entity.HasIndex(x => x.Status);
            entity.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Province>()
            .HasMany(p => p.Cities)
            .WithOne(c => c.Province)
            .HasForeignKey(c => c.ProvinceId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<RequestContact>()
            .HasKey(rc => new { rc.RequestId, rc.ContactId });

        modelBuilder.Entity<RequestContact>()
            .HasOne(rc => rc.Request)
            .WithMany(r => r.RequestContacts)
            .HasForeignKey(rc => rc.RequestId);

        modelBuilder.Entity<RequestContact>()
            .HasOne(rc => rc.Contact)
            .WithMany()
            .HasForeignKey(rc => rc.ContactId);

        modelBuilder.Entity<Attachment>()
            .Property(a => a.Title)
            .HasMaxLength(200);

        modelBuilder.Entity<RequestAttachment>()
            .HasKey(ra => new { ra.RequestId, ra.AttachmentId });

        modelBuilder.Entity<RequestAttachment>()
            .HasOne(ra => ra.Request)
            .WithMany(r => r.Attachments)
            .HasForeignKey(ra => ra.RequestId);

        modelBuilder.Entity<RequestAttachment>()
            .HasOne(ra => ra.Attachment)
            .WithMany()
            .HasForeignKey(ra => ra.AttachmentId);

        modelBuilder.Entity<RequestEvent>()
            .HasOne(e => e.Request)
            .WithMany(r => r.Events)
            .HasForeignKey(e => e.RequestId);

        modelBuilder.Entity<RequestCaseInfo>()
            .HasKey(c => c.RequestId);

        modelBuilder.Entity<RequestCaseInfo>()
            .HasOne(c => c.Request)
            .WithOne(r => r.CaseInfo)
            .HasForeignKey<RequestCaseInfo>(c => c.RequestId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<RequestCaseInfo>()
            .HasOne(c => c.Province)
            .WithMany()
            .HasForeignKey(c => c.ProvinceId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<RequestCaseInfo>()
            .HasOne(c => c.City)
            .WithMany()
            .HasForeignKey(c => c.CityId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<RequestParty>(entity =>
        {
            entity.HasOne(p => p.Request)
                .WithMany(r => r.Parties)
                .HasForeignKey(p => p.RequestId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(p => p.Province)
                .WithMany()
                .HasForeignKey(p => p.ProvinceId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.City)
                .WithMany()
                .HasForeignKey(p => p.CityId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(p => new { p.RequestId, p.Role, p.SortOrder });
        });

        modelBuilder.Entity<RequestAgent>(entity =>
        {
            entity.HasOne(a => a.Request)
                .WithMany(r => r.Agents)
                .HasForeignKey(a => a.RequestId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(a => new { a.RequestId, a.Role, a.SortOrder });
        });

        modelBuilder.Entity<RequestAgentPlaintiff>(entity =>
        {
            entity.HasKey(p => new { p.AgentId, p.NationalCode });

            entity.HasOne(p => p.Agent)
                .WithMany(a => a.Plaintiffs)
                .HasForeignKey(p => p.AgentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RequestClaim>(entity =>
        {
            entity.HasOne(c => c.Request)
                .WithMany(r => r.Claims)
                .HasForeignKey(c => c.RequestId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(c => new { c.RequestId, c.SortOrder });
        });

        modelBuilder.Entity<RequestClaimDocument>(entity =>
        {
            entity.HasOne(d => d.Claim)
                .WithMany(c => c.Documents)
                .HasForeignKey(d => d.ClaimId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(d => new { d.ClaimId, d.SortOrder });
        });

        modelBuilder.Entity<ClaimSubject>(entity =>
        {
            entity.HasIndex(s => s.SortOrder);
        });

        modelBuilder.Entity<ClaimSubjectDocument>(entity =>
        {
            entity.HasOne(d => d.Subject)
                .WithMany(s => s.Documents)
                .HasForeignKey(d => d.SubjectId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(d => new { d.SubjectId, d.SortOrder });
        });

        modelBuilder.Entity<RequestComplaintSubject>(entity =>
        {
            entity.HasOne(c => c.Request)
                .WithMany(r => r.ComplaintSubjects)
                .HasForeignKey(c => c.RequestId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(c => c.Province)
                .WithMany()
                .HasForeignKey(c => c.ProvinceId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(c => c.City)
                .WithMany()
                .HasForeignKey(c => c.CityId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(c => new { c.RequestId, c.SortOrder });
        });

        modelBuilder.Entity<Request>()
            .HasOne(r => r.User)
            .WithMany()
            .HasForeignKey(r => r.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Request>()
            .HasOne(r => r.Office)
            .WithMany()
            .HasForeignKey(r => r.OfficeId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Request>()
            .HasOne(r => r.TargetOffice)
            .WithMany()
            .HasForeignKey(r => r.TargetOfficeId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<OfficeTicket>()
            .HasIndex(t => t.Code)
            .IsUnique();

        modelBuilder.Entity<OfficeTicket>()
            .HasOne(t => t.Request)
            .WithMany(r => r.Tickets)
            .HasForeignKey(t => t.RequestId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<OfficeTicket>()
            .HasOne(t => t.Office)
            .WithMany()
            .HasForeignKey(t => t.OfficeId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<OfficeTicket>()
            .HasOne(t => t.Citizen)
            .WithMany()
            .HasForeignKey(t => t.CitizenId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<TicketMessage>()
            .HasOne(m => m.Ticket)
            .WithMany(t => t.Messages)
            .HasForeignKey(m => m.TicketId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<TicketMessageAttachment>()
            .HasKey(a => new { a.TicketMessageId, a.AttachmentId });

        modelBuilder.Entity<TicketMessageAttachment>()
            .HasOne(a => a.TicketMessage)
            .WithMany(m => m.Attachments)
            .HasForeignKey(a => a.TicketMessageId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<TicketMessageAttachment>()
            .HasOne(a => a.Attachment)
            .WithMany()
            .HasForeignKey(a => a.AttachmentId);

        modelBuilder.Entity<Contact>()
            .HasOne(c => c.Province)
            .WithMany()
            .HasForeignKey(c => c.ProvinceId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Contact>()
            .HasOne(c => c.City)
            .WithMany()
            .HasForeignKey(c => c.CityId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<User>()
            .HasOne(u => u.Province)
            .WithMany()
            .HasForeignKey(u => u.ProvinceId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<User>()
            .HasOne(u => u.City)
            .WithMany()
            .HasForeignKey(u => u.CityId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.Property(x => x.ActorName).HasMaxLength(200);
            entity.Property(x => x.Action).HasMaxLength(100);
            entity.Property(x => x.EntityType).HasMaxLength(100);
            entity.Property(x => x.EntityId).HasMaxLength(100);
            entity.Property(x => x.Details).HasMaxLength(2000);
            entity.HasIndex(x => x.CreatedAt);
        });
    }
}
