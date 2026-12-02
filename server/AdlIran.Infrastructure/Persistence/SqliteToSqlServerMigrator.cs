using AdlIran.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AdlIran.Infrastructure.Persistence;

public static class SqliteToSqlServerMigrator
{
    public static void Migrate(AppDbContext target, string legacyPath, ILogger logger)
    {
        if (!File.Exists(legacyPath))
        {
            logger.LogWarning("Legacy SQLite database not found at {Path}; skipping migration.", legacyPath);
            return;
        }

        if (target.Users.Any())
        {
            logger.LogInformation("Target database already contains users; skipping SQLite migration.");
            return;
        }

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={legacyPath}")
            .Options;

        using var source = new AppDbContext(options);

        logger.LogInformation("Starting SQLite to SQL Server migration from {Path}.", legacyPath);

        target.Provinces.AddRange(source.Provinces.AsNoTracking()
            .Select(p => new Province { Id = p.Id, Name = p.Name })
            .ToList());
        target.SaveChanges();

        target.Cities.AddRange(source.Cities.AsNoTracking()
            .Select(c => new City { Id = c.Id, Name = c.Name, ProvinceId = c.ProvinceId })
            .ToList());
        target.SaveChanges();

        target.Users.AddRange(source.Users.AsNoTracking()
            .Select(u => new User
            {
                Id = u.Id,
                Mobile = u.Mobile,
                PasswordHash = u.PasswordHash,
                FirstName = u.FirstName,
                LastName = u.LastName,
                NationalCode = u.NationalCode,
                FatherName = u.FatherName,
                Gender = u.Gender,
                BirthDate = u.BirthDate,
                Address = u.Address,
                PostalCode = u.PostalCode,
                ProvinceId = u.ProvinceId,
                CityId = u.CityId,
                IsProfileComplete = u.IsProfileComplete,
                Role = u.Role,
                CreatedAt = u.CreatedAt
            })
            .ToList());
        target.SaveChanges();

        target.Contacts.AddRange(source.Contacts.AsNoTracking()
            .Select(c => new Contact
            {
                Id = c.Id,
                UserId = c.UserId,
                Kind = c.Kind,
                FirstName = c.FirstName,
                LastName = c.LastName,
                CompanyName = c.CompanyName,
                NationalCode = c.NationalCode,
                FidaCode = c.FidaCode,
                RegistrationNumber = c.RegistrationNumber,
                RegistrationDate = c.RegistrationDate,
                Gender = c.Gender,
                BirthDate = c.BirthDate,
                FatherName = c.FatherName,
                Mobile = c.Mobile,
                ProvinceId = c.ProvinceId,
                CityId = c.CityId,
                Address = c.Address,
                CreatedAt = c.CreatedAt
            })
            .ToList());
        target.SaveChanges();

        target.Requests.AddRange(source.Requests.AsNoTracking()
            .Select(r => new Request
            {
                Id = r.Id,
                TrackingCode = r.TrackingCode,
                UserId = r.UserId,
                Kind = r.Kind,
                ApplicantType = r.ApplicantType,
                OfficeCode = r.OfficeCode,
                PowerOfAttorneyUrl = r.PowerOfAttorneyUrl,
                RepresentativeDocUrl = r.RepresentativeDocUrl,
                Subject = r.Subject,
                Content = r.Content,
                Status = r.Status,
                CurrentStep = r.CurrentStep,
                Amount = r.Amount,
                IsPaid = r.IsPaid,
                CreatedAt = r.CreatedAt,
                UpdatedAt = r.UpdatedAt,
                PaidAt = r.PaidAt,
                SubmittedAt = r.SubmittedAt,
                ReviewedAt = r.ReviewedAt,
                ReviewNote = r.ReviewNote,
                SignedAt = r.SignedAt,
                OfficeId = r.OfficeId,
                AcceptedAt = r.AcceptedAt,
                DueAt = r.DueAt,
                RevisionNote = r.RevisionNote
            })
            .ToList());
        target.SaveChanges();

        target.RequestContacts.AddRange(source.RequestContacts.AsNoTracking()
            .Select(rc => new RequestContact { RequestId = rc.RequestId, ContactId = rc.ContactId })
            .ToList());
        target.SaveChanges();

        target.Attachments.AddRange(source.Attachments.AsNoTracking()
            .Select(a => new Attachment
            {
                Id = a.Id,
                UserId = a.UserId,
                FileName = a.FileName,
                StoredName = a.StoredName,
                ContentType = a.ContentType,
                Size = a.Size,
                Url = a.Url,
                CreatedAt = a.CreatedAt
            })
            .ToList());
        target.SaveChanges();

        target.RequestAttachments.AddRange(source.RequestAttachments.AsNoTracking()
            .Select(ra => new RequestAttachment { RequestId = ra.RequestId, AttachmentId = ra.AttachmentId })
            .ToList());
        target.SaveChanges();

        target.RequestEvents.AddRange(source.RequestEvents.AsNoTracking()
            .Select(e => new RequestEvent
            {
                Id = e.Id,
                RequestId = e.RequestId,
                Title = e.Title,
                Description = e.Description,
                Actor = e.Actor,
                CreatedAt = e.CreatedAt
            })
            .ToList());
        target.SaveChanges();

        target.OfficeTickets.AddRange(source.OfficeTickets.AsNoTracking()
            .Select(t => new OfficeTicket
            {
                Id = t.Id,
                Code = t.Code,
                RequestId = t.RequestId,
                OfficeId = t.OfficeId,
                CitizenId = t.CitizenId,
                Category = t.Category,
                Subject = t.Subject,
                Description = t.Description,
                Status = t.Status,
                CloseReason = t.CloseReason,
                CreatedAt = t.CreatedAt,
                UpdatedAt = t.UpdatedAt,
                ClosedAt = t.ClosedAt,
                DueAt = t.DueAt
            })
            .ToList());
        target.SaveChanges();

        target.TicketMessages.AddRange(source.TicketMessages.AsNoTracking()
            .Select(m => new TicketMessage
            {
                Id = m.Id,
                TicketId = m.TicketId,
                Author = m.Author,
                AuthorId = m.AuthorId,
                AuthorName = m.AuthorName,
                Body = m.Body,
                CreatedAt = m.CreatedAt
            })
            .ToList());
        target.SaveChanges();

        logger.LogInformation(
            "SQLite migration completed: {Users} users, {Requests} requests, {Tickets} tickets.",
            target.Users.Count(),
            target.Requests.Count(),
            target.OfficeTickets.Count());
    }
}
