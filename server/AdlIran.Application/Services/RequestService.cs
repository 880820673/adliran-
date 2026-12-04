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
            throw AppErrors.BadRequest("Ø¨Ø±Ø§ÛŒ Ø¯Ø±Ø®ÙˆØ§Ø³Øª Ø¨Ù‡â€ŒØ¹Ù†ÙˆØ§Ù† ÙˆÚ©ÛŒÙ„ØŒ Ø¨Ø§Ø±Ú¯Ø°Ø§Ø±ÛŒ ØªØµÙˆÛŒØ± ÙˆÚ©Ø§Ù„Øªâ€ŒÙ†Ø§Ù…Ù‡ Ø§Ù„Ø²Ø§Ù…ÛŒ Ø§Ø³Øª.");
        }

        if (request.ApplicantType == ApplicantType.Representative && string.IsNullOrWhiteSpace(request.RepresentativeDocUrl))
        {
            throw AppErrors.BadRequest("Ø¨Ø±Ø§ÛŒ Ø¯Ø±Ø®ÙˆØ§Ø³Øª Ø¨Ù‡â€ŒØ¹Ù†ÙˆØ§Ù† Ù†Ù…Ø§ÛŒÙ†Ø¯Ù‡ØŒ Ø¨Ø§Ø±Ú¯Ø°Ø§Ø±ÛŒ ÙØ§ÛŒÙ„ Ù†Ù…Ø§ÛŒÙ†Ø¯Ú¯ÛŒ Ø§Ù„Ø²Ø§Ù…ÛŒ Ø§Ø³Øª.");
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
            Title = $"Ø«Ø¨Øª {Labels.Kind(entity.Kind)}",
            Description = $"Ø¯Ø±Ø®ÙˆØ§Ø³Øª Ø¨Ø§ Ù†ÙˆØ¹ Ø¯Ø±Ø®ÙˆØ§Ø³Øªâ€ŒÚ©Ù†Ù†Ø¯Ù‡ Â«{Labels.Applicant(entity.ApplicantType)}Â» Ø§ÛŒØ¬Ø§Ø¯ Ø´Ø¯.",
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
            throw AppErrors.BadRequest("Ø§ÛŒÙ† Ø¯Ø±Ø®ÙˆØ§Ø³Øª Ø¯ÛŒÚ¯Ø± Ù‚Ø§Ø¨Ù„ ÙˆÛŒØ±Ø§ÛŒØ´ Ù†ÛŒØ³Øª.");
        }

        var validIds = await db.Contacts
            .Where(c => c.UserId == userId && request.ContactIds.Contains(c.Id))
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);

        if (validIds.Count != request.ContactIds.Distinct().Count())
        {
            throw AppErrors.BadRequest("ÛŒÚ©ÛŒ Ø§Ø² Ù…Ø®Ø§Ø·Ø¨ÛŒÙ† Ø§Ù†ØªØ®Ø§Ø¨â€ŒØ´Ø¯Ù‡ Ù…Ø¹ØªØ¨Ø± Ù†ÛŒØ³Øª.");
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
            Title = "Ø«Ø¨Øª Ù…Ø®Ø§Ø·Ø¨ÛŒÙ†",
            Description = $"{validIds.Count} Ù…Ø®Ø§Ø·Ø¨ Ø¨Ø±Ø§ÛŒ Ø§ÛŒÙ† Ø¯Ø±Ø®ÙˆØ§Ø³Øª Ø«Ø¨Øª Ø´Ø¯.",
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
            throw AppErrors.BadRequest("Ø§ÛŒÙ† Ø¯Ø±Ø®ÙˆØ§Ø³Øª Ø¯ÛŒÚ¯Ø± Ù‚Ø§Ø¨Ù„ ÙˆÛŒØ±Ø§ÛŒØ´ Ù†ÛŒØ³Øª.");
        }

        if (string.IsNullOrWhiteSpace(request.Subject) || string.IsNullOrWhiteSpace(request.Content))
        {
            throw AppErrors.BadRequest("Ù…ÙˆØ¶ÙˆØ¹ Ùˆ Ù…Ø­ØªÙˆØ§ÛŒ Ø¯Ø±Ø®ÙˆØ§Ø³Øª Ø§Ù„Ø²Ø§Ù…ÛŒ Ø§Ø³Øª.");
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
            Title = "Ø«Ø¨Øª Ù…ÙˆØ¶ÙˆØ¹ Ùˆ Ù…Ø­ØªÙˆØ§",
            Description = $"Ù…ÙˆØ¶ÙˆØ¹ Â«{entity.Subject}Â» Ø«Ø¨Øª Ø´Ø¯.",
            Actor = actorName
        });

        await db.SaveChangesAsync(cancellationToken);
        return await LoadDetailAsync(entity.Id, cancellationToken);
    }

    public async Task<RequestDetailDto> SaveDetailsAsync(Guid id, SaveRequestDetailsDto request, Guid userId, string? actorName, CancellationToken cancellationToken = default)
    {
        var entity = await db.LoadDetailAsync(id, cancellationToken);

        if (entity is null)
        {
            throw AppErrors.NotFound();
        }

        if (entity.UserId != userId)
        {
            throw AppErrors.Forbidden();
        }

        if (entity.Status != RequestStatus.Draft && entity.Status != RequestStatus.NeedsRevision)
        {
            throw AppErrors.BadRequest("Ø§ÛŒÙ† Ø¯Ø±Ø®ÙˆØ§Ø³Øª Ø¯ÛŒÚ¯Ø± Ù‚Ø§Ø¨Ù„ ÙˆÛŒØ±Ø§ÛŒØ´ Ù†ÛŒØ³Øª.");
        }

        var changed = new List<string>();

        if (request.CaseInfo is { } caseInput)
        {
            if (entity.Kind is not (RequestKind.Layeh or RequestKind.Dadkhast or RequestKind.Shekvaieh))
            {
                throw AppErrors.BadRequest("Ø¨Ø®Ø´ Ø§Ø·Ù„Ø§Ø¹Ø§Øª Ù¾Ø±ÙˆÙ†Ø¯Ù‡ Ø¨Ø±Ø§ÛŒ Ø§ÛŒÙ† Ù†ÙˆØ¹ Ø¯Ø±Ø®ÙˆØ§Ø³Øª ØªØ¹Ø±ÛŒÙ Ù†Ø´Ø¯Ù‡ Ø§Ø³Øª.");
            }

            var info = entity.CaseInfo;
            if (info is null)
            {
                info = new RequestCaseInfo { RequestId = entity.Id };
                db.RequestCaseInfos.Add(info);
                entity.CaseInfo = info;
            }

            info.LookupMode = ParseEnum<CaseLookupMode>(caseInput.LookupMode, "Ù†Ø­ÙˆÙ‡ ÙˆØ§Ú©Ø´ÛŒ Ù¾Ø±ÙˆÙ†Ø¯Ù‡");
            info.CaseNumber = Clean(caseInput.CaseNumber);
            info.CaseSubRow = Clean(caseInput.CaseSubRow);
            info.ArchiveNumber = Clean(caseInput.ArchiveNumber);
            info.Category = ParseEnum<CaseCategory>(caseInput.Category, "Ù…ÙˆØ¶ÙˆØ¹ Ù¾Ø±ÙˆÙ†Ø¯Ù‡");
            info.ProvinceId = caseInput.ProvinceId;
            info.CityId = caseInput.CityId;
            info.CourtName = Clean(caseInput.CourtName);
            info.PoliceProvinceId = caseInput.PoliceProvinceId;
            info.PoliceCityId = caseInput.PoliceCityId;
            info.PoliceStation = Clean(caseInput.PoliceStation);
            info.UpdatedAt = DateTime.UtcNow;
            changed.Add("Ø§Ø·Ù„Ø§Ø¹Ø§Øª Ù¾Ø±ÙˆÙ†Ø¯Ù‡");
        }

        if (request.Parties is { } partiesInput)
        {
            if (entity.Kind is not (RequestKind.Dadkhast or RequestKind.Shekvaieh))
            {
                throw AppErrors.BadRequest("Ø¨Ø®Ø´ Ø·Ø±Ùâ€ŒÙ‡Ø§ÛŒ Ø³Ù†Ø¯ Ø¨Ø±Ø§ÛŒ Ø§ÛŒÙ† Ù†ÙˆØ¹ Ø¯Ø±Ø®ÙˆØ§Ø³Øª ØªØ¹Ø±ÛŒÙ Ù†Ø´Ø¯Ù‡ Ø§Ø³Øª.");
            }

            db.RequestParties.RemoveRange(entity.Parties);
            entity.Parties.Clear();

            var sortOrder = 0;
            foreach (var item in partiesInput)
            {
                var role = ParseEnum<RequestPartyRole>(item.Role, "Ù†Ù‚Ø´ Ø·Ø±Ù Ø³Ù†Ø¯")
                    ?? throw AppErrors.BadRequest("Ù†Ù‚Ø´ Ø·Ø±Ù Ø³Ù†Ø¯ Ø±Ø§ Ù…Ø´Ø®Øµ Ú©Ù†ÛŒØ¯.");
                var type = ParseEnum<RequestPartyType>(item.Type, "Ù†ÙˆØ¹ Ø·Ø±Ù Ø³Ù†Ø¯")
                    ?? throw AppErrors.BadRequest("Ù†ÙˆØ¹ Ø·Ø±Ù Ø³Ù†Ø¯ Ø±Ø§ Ù…Ø´Ø®Øµ Ú©Ù†ÛŒØ¯.");

                var party = new RequestParty
                {
                    RequestId = entity.Id,
                    Role = role,
                    Type = type,
                    SortOrder = sortOrder++,
                    FirstName = Clean(item.FirstName),
                    LastName = Clean(item.LastName),
                    CompanyName = Clean(item.CompanyName),
                    NationalCode = Clean(item.NationalCode),
                    LegalId = Clean(item.LegalId),
                    RegistrationNumber = Clean(item.RegistrationNumber),
                    RegistrationDate = item.RegistrationDate,
                    Gender = Clean(item.Gender),
                    BirthDate = item.BirthDate,
                    FatherName = Clean(item.FatherName),
                    Mobile = Clean(item.Mobile),
                    ProvinceId = item.ProvinceId,
                    CityId = item.CityId,
                    Address = Clean(item.Address),
                    RepFirstName = Clean(item.RepFirstName),
                    RepLastName = Clean(item.RepLastName),
                    RepNationalCode = Clean(item.RepNationalCode),
                    RepGender = Clean(item.RepGender),
                    RepBirthDate = item.RepBirthDate,
                    RepFatherName = Clean(item.RepFatherName),
                    RepMobile = Clean(item.RepMobile),
                    RepAddress = Clean(item.RepAddress)
                };

                db.RequestParties.Add(party);
            }

            changed.Add("Ø·Ø±Ùâ€ŒÙ‡Ø§ÛŒ Ø³Ù†Ø¯");
        }

        if (request.Claims is { } claimsInput)
        {
            if (entity.Kind != RequestKind.Dadkhast)
            {
                throw AppErrors.BadRequest("Ø¨Ø®Ø´ Ø®ÙˆØ§Ø³ØªÙ‡â€ŒÙ‡Ø§ Ø¨Ø±Ø§ÛŒ Ø§ÛŒÙ† Ù†ÙˆØ¹ Ø¯Ø±Ø®ÙˆØ§Ø³Øª ØªØ¹Ø±ÛŒÙ Ù†Ø´Ø¯Ù‡ Ø§Ø³Øª.");
            }

            db.RequestClaims.RemoveRange(entity.Claims);
            entity.Claims.Clear();

            var sortOrder = 0;
            foreach (var item in claimsInput)
            {
                var costType = ParseEnum<ClaimCostType>(item.CostType, "Ù†ÙˆØ¹ Ù‡Ø²ÛŒÙ†Ù‡") ?? ClaimCostType.Fixed;
                var claim = new RequestClaim
                {
                    RequestId = entity.Id,
                    SortOrder = sortOrder++,
                    Subject = Clean(item.Subject) ?? string.Empty,
                    Description = Clean(item.Description),
                    CostType = costType,
                    Amount = item.Amount
                };

                db.RequestClaims.Add(claim);
            }

            changed.Add("Ø®ÙˆØ§Ø³ØªÙ‡");
        }

        if (request.ComplaintSubjects is { } subjectsInput)
        {
            if (entity.Kind != RequestKind.Shekvaieh)
            {
                throw AppErrors.BadRequest("Ø¨Ø®Ø´ Ù…ÙˆØ¶ÙˆØ¹Ø§Øª Ø´Ú©Ø§ÛŒØª Ø¨Ø±Ø§ÛŒ Ø§ÛŒÙ† Ù†ÙˆØ¹ Ø¯Ø±Ø®ÙˆØ§Ø³Øª ØªØ¹Ø±ÛŒÙ Ù†Ø´Ø¯Ù‡ Ø§Ø³Øª.");
            }

            db.RequestComplaintSubjects.RemoveRange(entity.ComplaintSubjects);
            entity.ComplaintSubjects.Clear();

            var sortOrder = 0;
            foreach (var item in subjectsInput)
            {
                var subject = new RequestComplaintSubject
                {
                    RequestId = entity.Id,
                    SortOrder = sortOrder++,
                    Subject = Clean(item.Subject) ?? string.Empty,
                    CrimeDate = item.CrimeDate,
                    ProvinceId = item.ProvinceId,
                    CityId = item.CityId,
                    Place = Clean(item.Place),
                    FinancialLoss = item.FinancialLoss
                };

                db.RequestComplaintSubjects.Add(subject);
            }

            changed.Add("Ù…ÙˆØ¶ÙˆØ¹Ø§Øª Ø´Ú©Ø§ÛŒØª");
        }

        if (changed.Count == 0)
        {
            throw AppErrors.BadRequest("Ø¯Ø§Ø¯Ù‡â€ŒØ§ÛŒ Ø¨Ø±Ø§ÛŒ Ø°Ø®ÛŒØ±Ù‡ Ø§Ø±Ø³Ø§Ù„ Ù†Ø´Ø¯Ù‡ Ø§Ø³Øª.");
        }

        entity.CurrentStep = Math.Max(entity.CurrentStep, 3);
        entity.UpdatedAt = DateTime.UtcNow;

        db.RequestEvents.Add(new RequestEvent
        {
            RequestId = entity.Id,
            Title = "Ø«Ø¨Øª Ø§Ø·Ù„Ø§Ø¹Ø§Øª Ø¯Ø±Ø®ÙˆØ§Ø³Øª",
            Description = $"Ù…ÙˆØ§Ø±Ø¯ Ø«Ø¨Øªâ€ŒØ´Ø¯Ù‡: {string.Join("ØŒ ", changed)}.",
            Actor = actorName
        });

        await db.SaveChangesAsync(cancellationToken);
        return await LoadDetailAsync(entity.Id, cancellationToken);
    }

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static TEnum? ParseEnum<TEnum>(string? value, string label) where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (!Enum.TryParse<TEnum>(value.Trim(), true, out var parsed) || !Enum.IsDefined(parsed))
        {
            throw AppErrors.BadRequest($"{label} Ù…Ø¹ØªØ¨Ø± Ù†ÛŒØ³Øª.");
        }

        return parsed;
    }

    public async Task<RequestDetailDto> PayAsync(Guid id, Guid userId, string? actorName, CancellationToken cancellationToken = default)
    {
        var entity = await db.LoadDetailAsync(id, cancellationToken);

        if (entity is null)
        {
            throw AppErrors.NotFound();
        }

        if (!entity.IsPaid && entity.Status != RequestStatus.Draft && entity.Status != RequestStatus.AwaitingPayment)
        {
            throw AppErrors.BadRequest("Ø§ÛŒÙ† Ø¯Ø±Ø®ÙˆØ§Ø³Øª Ø¯Ø± ÙˆØ¶Ø¹ÛŒØª Ù‚Ø§Ø¨Ù„ Ù¾Ø±Ø¯Ø§Ø®Øª Ù†ÛŒØ³Øª.");
        }

        if (entity.UserId != userId)
        {
            throw AppErrors.Forbidden();
        }

        if (entity.RequestContacts.Count == 0 && entity.Kind == RequestKind.Ekharnameh)
        {
            throw AppErrors.BadRequest("Ø­Ø¯Ø§Ù‚Ù„ ÛŒÚ© Ù…Ø®Ø§Ø·Ø¨ Ø¨Ø±Ø§ÛŒ Ø¯Ø±Ø®ÙˆØ§Ø³Øª Ø«Ø¨Øª Ú©Ù†ÛŒØ¯.");
        }

        ValidateReadyToSubmit(entity);

        entity.IsPaid = true;
        entity.PaidAt = DateTime.UtcNow;
        entity.SubmittedAt ??= DateTime.UtcNow;
        entity.Status = RequestStatus.AwaitingOffice;
        entity.CurrentStep = 6;
        entity.UpdatedAt = DateTime.UtcNow;

        db.RequestEvents.Add(new RequestEvent
        {
            RequestId = entity.Id,
            Title = "Ù¾Ø±Ø¯Ø§Ø®Øª Ù‡Ø²ÛŒÙ†Ù‡ Ø®Ø¯Ù…Ø§Øª",
            Description = $"Ù…Ø¨Ù„Øº {entity.Amount:N0} ØªÙˆÙ…Ø§Ù† Ù¾Ø±Ø¯Ø§Ø®Øª Ùˆ Ø¯Ø±Ø®ÙˆØ§Ø³Øª Ø¨Ù‡ Ø¯ÙØ§ØªØ± Ù‚Ø¶Ø§ÛŒÛŒ Ø§Ø±Ø³Ø§Ù„ Ø´Ø¯.",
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
            throw AppErrors.BadRequest("Ø§ÛŒÙ† Ø¯Ø±Ø®ÙˆØ§Ø³Øª Ø¯Ø± ÙˆØ¶Ø¹ÛŒØª Ù¾Ø±Ø¯Ø§Ø®Øª Ù‡Ø²ÛŒÙ†Ù‡ Ø¯Ø§Ø¯Ø±Ø³ÛŒ Ù†ÛŒØ³Øª.");
        }

        entity.Status = RequestStatus.AwaitingSignature;
        entity.CurrentStep = 8;
        entity.UpdatedAt = DateTime.UtcNow;

        db.RequestEvents.Add(new RequestEvent
        {
            RequestId = entity.Id,
            Title = "Ù¾Ø±Ø¯Ø§Ø®Øª Ù‡Ø²ÛŒÙ†Ù‡ Ø¯Ø§Ø¯Ø±Ø³ÛŒ",
            Description = $"Ù…Ø¨Ù„Øº {CourtFees.For(entity.Kind):N0} ØªÙˆÙ…Ø§Ù† Ø¨Ø§Ø¨Øª Ù‡Ø²ÛŒÙ†Ù‡ Ø¯Ø§Ø¯Ø±Ø³ÛŒ Ù¾Ø±Ø¯Ø§Ø®Øª Ø´Ø¯ Ùˆ Ø³Ù†Ø¯ Ø¢Ù…Ø§Ø¯Ù‡ Ø§Ù…Ø¶Ø§Ø³Øª.",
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
            throw AppErrors.BadRequest("Ø§ÛŒÙ† Ø¯Ø±Ø®ÙˆØ§Ø³Øª Ø¯Ø± ÙˆØ¶Ø¹ÛŒØª Ø§Ù…Ø¶Ø§ Ù†ÛŒØ³Øª.");
        }

        entity.Status = RequestStatus.Completed;
        entity.SignedAt = DateTime.UtcNow;
        entity.UpdatedAt = DateTime.UtcNow;
        db.RequestEvents.Add(new RequestEvent
        {
            RequestId = entity.Id,
            Title = "Ø§Ù…Ø¶Ø§ÛŒ Ø§Ù„Ú©ØªØ±ÙˆÙ†ÛŒÚ©ÛŒ",
            Description = "Ø³Ù†Ø¯ ØªÙˆØ³Ø· Ø¯Ø±Ø®ÙˆØ§Ø³Øªâ€ŒÚ©Ù†Ù†Ø¯Ù‡ Ø§Ù…Ø¶Ø§ Ùˆ Ù†Ù‡Ø§ÛŒÛŒ Ø´Ø¯.",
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
            throw AppErrors.BadRequest("Ø§ÛŒÙ† Ø¯Ø±Ø®ÙˆØ§Ø³Øª Ø¯Ø± ÙˆØ¶Ø¹ÛŒØª Ù†ÛŒØ§Ø²Ù…Ù†Ø¯ ÙˆÛŒØ±Ø§ÛŒØ´ Ù†ÛŒØ³Øª.");
        }

        if (string.IsNullOrWhiteSpace(entity.Subject) || string.IsNullOrWhiteSpace(entity.Content))
        {
            throw AppErrors.BadRequest("Ù…ÙˆØ¶ÙˆØ¹ Ùˆ Ù…Ø­ØªÙˆØ§ÛŒ Ø¯Ø±Ø®ÙˆØ§Ø³Øª Ø±Ø§ ØªÚ©Ù…ÛŒÙ„ Ú©Ù†ÛŒØ¯.");
        }

        entity.Status = RequestStatus.Revised;
        entity.CurrentStep = 6;
        entity.UpdatedAt = DateTime.UtcNow;
        db.RequestEvents.Add(new RequestEvent
        {
            RequestId = entity.Id,
            Title = "Ø§Ø±Ø³Ø§Ù„ Ù…Ø¬Ø¯Ø¯ Ù¾Ø³ Ø§Ø² ÙˆÛŒØ±Ø§ÛŒØ´",
            Description = "Ø§Ø·Ù„Ø§Ø¹Ø§Øª Ø¯Ø±Ø®ÙˆØ§Ø³Øª ØªÙˆØ³Ø· Ù…ØªÙ‚Ø§Ø¶ÛŒ Ø§ØµÙ„Ø§Ø­ Ùˆ Ø¨Ø±Ø§ÛŒ Ø¨Ø§Ø²Ø¨ÛŒÙ†ÛŒ Ù…Ø¬Ø¯Ø¯ Ø¨Ù‡ Ø¯ÙØªØ± Ø§Ø±Ø³Ø§Ù„ Ø´Ø¯.",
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
            throw AppErrors.BadRequest("Ø§ÛŒÙ† ØªÛŒÚ©Øª Ø¨Ø³ØªÙ‡ Ø´Ø¯Ù‡ Ø§Ø³Øª Ùˆ Ø§Ù…Ú©Ø§Ù† Ø§Ø±Ø³Ø§Ù„ Ù¾ÛŒØ§Ù… Ù†Ø¯Ø§Ø±Ø¯.");
        }

        var body = input.Body?.Trim() ?? string.Empty;
        var attachmentIds = input.AttachmentIds?.Distinct().ToList() ?? [];
        if (body.Length == 0 && attachmentIds.Count == 0)
        {
            throw AppErrors.BadRequest("Ù…ØªÙ† Ù¾ÛŒØ§Ù… ÛŒØ§ Ø­Ø¯Ø§Ù‚Ù„ ÛŒÚ© ÙØ§ÛŒÙ„ Ø±Ø§ ÙˆØ§Ø±Ø¯ Ú©Ù†ÛŒØ¯.");
        }

        var attachments = attachmentIds.Count == 0
            ? new List<Attachment>()
            : await db.Attachments
                .Where(a => a.UserId == userId && attachmentIds.Contains(a.Id))
                .ToListAsync(cancellationToken);

        if (attachments.Count != attachmentIds.Count)
        {
            throw AppErrors.BadRequest("Ø¨Ø±Ø®ÛŒ Ø§Ø² ÙØ§ÛŒÙ„â€ŒÙ‡Ø§ÛŒ Ø§Ù†ØªØ®Ø§Ø¨â€ŒØ´Ø¯Ù‡ Ù…Ø¹ØªØ¨Ø± Ù†ÛŒØ³ØªÙ†Ø¯.");
        }

        var message = new TicketMessage
        {
            TicketId = ticket.Id,
            Author = TicketAuthor.Citizen,
            AuthorId = userId,
            AuthorName = actorName ?? "Ø¯Ø±Ø®ÙˆØ§Ø³Øªâ€ŒØ¯Ù‡Ù†Ø¯Ù‡",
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

    public async Task<RequestDetailDto> CreateTicketAsync(
        Guid requestId,
        CreateCitizenTicketDto input,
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

        if (request.OfficeId is null)
        {
            throw AppErrors.BadRequest("ابتدا باید درخواست توسط دفتر قضایی پذیرفته شود.");
        }

        var subject = input.Subject?.Trim() ?? string.Empty;
        var description = input.Description?.Trim() ?? string.Empty;
        if (subject.Length == 0 || description.Length == 0)
        {
            throw AppErrors.BadRequest("موضوع و متن تیکت الزامی است.");
        }

        var category = Labels.TicketCategories.Contains(input.Category)
            ? input.Category
            : Labels.TicketCategories[0];

        var ticket = new OfficeTicket
        {
            Code = await GenerateTicketCodeAsync(cancellationToken),
            RequestId = request.Id,
            OfficeId = request.OfficeId.Value,
            CitizenId = request.UserId,
            Category = category,
            Subject = subject,
            Description = description,
            Status = TicketStatus.Open,
            DueAt = DateTime.UtcNow.AddHours(48),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        ticket.Messages.Add(new TicketMessage
        {
            TicketId = ticket.Id,
            Author = TicketAuthor.Citizen,
            AuthorId = userId,
            AuthorName = actorName ?? "درخواست‌دهنده",
            Body = description,
            CreatedAt = DateTime.UtcNow
        });
        db.OfficeTickets.Add(ticket);

        db.RequestEvents.Add(new RequestEvent
        {
            RequestId = request.Id,
            Title = "ثبت تیکت برای دفتر قضایی",
            Description = $"تیکت «{subject}» برای این درخواست ثبت شد.",
            Actor = actorName,
            CreatedAt = DateTime.UtcNow
        });

        await db.SaveChangesAsync(cancellationToken);
        await notifications.NotifyOfficeTicketReplyAsync(ticket.Id, description, cancellationToken);
        return await LoadDetailAsync(requestId, cancellationToken);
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

    private static void ValidateReadyToSubmit(Request request)
    {
        if (string.IsNullOrWhiteSpace(request.Subject) || string.IsNullOrWhiteSpace(request.Content))
        {
            throw AppErrors.BadRequest("Ù…ÙˆØ¶ÙˆØ¹ Ùˆ Ù…Ø­ØªÙˆØ§ÛŒ Ø¯Ø±Ø®ÙˆØ§Ø³Øª Ø±Ø§ ØªÚ©Ù…ÛŒÙ„ Ú©Ù†ÛŒØ¯.");
        }

        var info = request.CaseInfo;

        switch (request.Kind)
        {
            case RequestKind.Layeh:
            {
                if (info is null || info.LookupMode is null)
                {
                    throw AppErrors.BadRequest("Ø§Ø·Ù„Ø§Ø¹Ø§Øª Ù¾Ø±ÙˆÙ†Ø¯Ù‡â€ŒÛŒ Ù…Ø±ØªØ¨Ø· Ø±Ø§ ØªÚ©Ù…ÛŒÙ„ Ú©Ù†ÛŒØ¯.");
                }

                if (info.LookupMode == CaseLookupMode.FileNumber &&
                    (string.IsNullOrWhiteSpace(info.CaseNumber) || string.IsNullOrWhiteSpace(info.CaseSubRow)))
                {
                    throw AppErrors.BadRequest("Ø´Ù…Ø§Ø±Ù‡ Ù¾Ø±ÙˆÙ†Ø¯Ù‡ Ùˆ Ø±Ø¯ÛŒÙ ÙØ±Ø¹ÛŒ Ø§Ù„Ø²Ø§Ù…ÛŒ Ø§Ø³Øª.");
                }

                if (info.LookupMode == CaseLookupMode.ArchiveNumber && string.IsNullOrWhiteSpace(info.ArchiveNumber))
                {
                    throw AppErrors.BadRequest("Ø´Ù…Ø§Ø±Ù‡ Ø¨Ø§ÛŒÚ¯Ø§Ù†ÛŒ Ø§Ù„Ø²Ø§Ù…ÛŒ Ø§Ø³Øª.");
                }

                if (info.ProvinceId is null || info.CityId is null || string.IsNullOrWhiteSpace(info.CourtName))
                {
                    throw AppErrors.BadRequest("Ø§Ø³ØªØ§Ù†ØŒ Ø´Ù‡Ø± Ùˆ Ù…Ø±Ø¬Ø¹ Ù‚Ø¶Ø§ÛŒÛŒ Ù¾Ø±ÙˆÙ†Ø¯Ù‡ Ø±Ø§ Ø§Ù†ØªØ®Ø§Ø¨ Ú©Ù†ÛŒØ¯.");
                }

                break;
            }

            case RequestKind.Dadkhast:
            {
                if (!request.Parties.Any(p => p.Role == RequestPartyRole.Defendant))
                {
                    throw AppErrors.BadRequest("Ø­Ø¯Ø§Ù‚Ù„ ÛŒÚ© Ø®ÙˆØ§Ù†Ø¯Ù‡ Ø¨Ø±Ø§ÛŒ Ø¯Ø§Ø¯Ø®ÙˆØ§Ø³Øª Ø«Ø¨Øª Ú©Ù†ÛŒØ¯.");
                }

                if (request.Claims.Count == 0 || request.Claims.All(c => string.IsNullOrWhiteSpace(c.Subject)))
                {
                    throw AppErrors.BadRequest("Ø­Ø¯Ø§Ù‚Ù„ ÛŒÚ© Ø®ÙˆØ§Ø³ØªÙ‡ Ø¨Ø±Ø§ÛŒ Ø¯Ø§Ø¯Ø®ÙˆØ§Ø³Øª Ø«Ø¨Øª Ú©Ù†ÛŒØ¯.");
                }

                if (info is null || info.Category is null || info.ProvinceId is null ||
                    info.CityId is null || string.IsNullOrWhiteSpace(info.CourtName))
                {
                    throw AppErrors.BadRequest("Ù…ÙˆØ¶ÙˆØ¹ Ù¾Ø±ÙˆÙ†Ø¯Ù‡ Ùˆ Ù…Ø±Ø¬Ø¹ Ù‚Ø¶Ø§ÛŒÛŒ Ø±Ø§ ØªÚ©Ù…ÛŒÙ„ Ú©Ù†ÛŒØ¯.");
                }

                break;
            }

            case RequestKind.Shekvaieh:
            {
                if (!request.Parties.Any(p => p.Role == RequestPartyRole.Defendant))
                {
                    throw AppErrors.BadRequest("Ø­Ø¯Ø§Ù‚Ù„ ÛŒÚ© Ù…Ø´ØªÚ©ÛŒâ€ŒØ¹Ù†Ù‡ Ø¨Ø±Ø§ÛŒ Ø´Ú©ÙˆØ§ÛŒÛŒÙ‡ Ø«Ø¨Øª Ú©Ù†ÛŒØ¯.");
                }

                if (request.ComplaintSubjects.Count == 0)
                {
                    throw AppErrors.BadRequest("Ø­Ø¯Ø§Ù‚Ù„ ÛŒÚ© Ù…ÙˆØ¶ÙˆØ¹ Ø´Ú©Ø§ÛŒØª Ø«Ø¨Øª Ú©Ù†ÛŒØ¯.");
                }

                if (info is null || info.ProvinceId is null || info.CityId is null ||
                    string.IsNullOrWhiteSpace(info.CourtName))
                {
                    throw AppErrors.BadRequest("Ù…Ø±Ø¬Ø¹ Ù‚Ø¶Ø§ÛŒÛŒ Ù…Ø­Ù„ ÙˆÙ‚ÙˆØ¹ Ø¬Ø±Ù… Ø±Ø§ ØªÚ©Ù…ÛŒÙ„ Ú©Ù†ÛŒØ¯.");
                }

                if (info.PoliceProvinceId is null || info.PoliceCityId is null ||
                    string.IsNullOrWhiteSpace(info.PoliceStation))
                {
                    throw AppErrors.BadRequest("Ú©Ù„Ø§Ù†ØªØ±ÛŒ Ù…Ø­Ù„ ÙˆÙ‚ÙˆØ¹ Ø¬Ø±Ù… Ø±Ø§ ØªÚ©Ù…ÛŒÙ„ Ú©Ù†ÛŒØ¯.");
                }

                break;
            }
        }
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
