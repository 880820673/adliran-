using AdlIran.Application.Abstractions;
using AdlIran.Application.Common;
using AdlIran.Application.Contracts;
using AdlIran.Domain;
using Microsoft.EntityFrameworkCore;

namespace AdlIran.Application.Services;

public class RequestService(IApplicationDbContext db, BaleNotificationService notifications, WalletService wallet)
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
            throw AppErrors.BadRequest("برای درخواست به‌عنوان وکیل، بارگذاری تصویر وکالت‌نامه الزامی است.");
        }

        if (request.ApplicantType == ApplicantType.Representative && string.IsNullOrWhiteSpace(request.RepresentativeDocUrl))
        {
            throw AppErrors.BadRequest("برای درخواست به‌عنوان نماینده، بارگذاری فایل نمایندگی الزامی است.");
        }

        var entity = new Request
        {
            UserId = userId,
            Kind = request.Kind,
            ApplicantType = request.ApplicantType,
            OfficeCode = request.OfficeCode,
            PowerOfAttorneyUrl = request.PowerOfAttorneyUrl,
            RepresentativeDocUrl = request.RepresentativeDocUrl,
            OtherDocuments = Clean(request.OtherDocuments),
            ExpertOpinionRequested = request.ExpertOpinionRequested,
            Amount = AmountFor(request.Kind),
            CurrentStep = 2,
            Status = RequestStatus.Draft,
            TrackingCode = await GenerateTrackingCodeAsync(cancellationToken)
        };

        entity.Events.Add(new RequestEvent
        {
            RequestId = entity.Id,
            Title = $"ثبت {Labels.Kind(entity.Kind)}",
            Description = $"درخواست با نوع درخواست‌کننده «{Labels.Applicant(entity.ApplicantType)}» ایجاد شد.",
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
            throw AppErrors.BadRequest("این درخواست دیگر قابل ویرایش نیست.");
        }

        var validIds = await db.Contacts
            .Where(c => c.UserId == userId && request.ContactIds.Contains(c.Id))
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);

        if (validIds.Count != request.ContactIds.Distinct().Count())
        {
            throw AppErrors.BadRequest("یکی از مخاطبین انتخاب‌شده معتبر نیست.");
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
            Title = "ثبت مخاطبین",
            Description = $"{validIds.Count} مخاطب برای این درخواست ثبت شد.",
            Actor = actorName
        });

        await db.SaveChangesAsync(cancellationToken);
        return await LoadDetailAsync(entity.Id, cancellationToken);
    }

    public async Task<RequestDetailDto> SaveDocumentsAsync(Guid id, SaveDocumentsDto request, Guid userId, string? actorName, CancellationToken cancellationToken = default)
    {
        var entity = await db.Requests
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId, cancellationToken);

        if (entity is null)
        {
            throw AppErrors.NotFound();
        }

        if (entity.Status != RequestStatus.Draft && entity.Status != RequestStatus.NeedsRevision)
        {
            throw AppErrors.BadRequest("این درخواست دیگر قابل ویرایش نیست.");
        }

        entity.OtherDocuments = Clean(request.OtherDocuments);
        entity.ExpertOpinionRequested = request.ExpertOpinionRequested;
        entity.UpdatedAt = DateTime.UtcNow;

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
            throw AppErrors.BadRequest("این درخواست دیگر قابل ویرایش نیست.");
        }

        if (entity.Kind != RequestKind.Layeh &&
            (string.IsNullOrWhiteSpace(request.Subject) || string.IsNullOrWhiteSpace(request.Content)))
        {
            throw AppErrors.BadRequest("موضوع و محتوای درخواست الزامی است.");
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
            Title = "ثبت موضوع و محتوا",
            Description = $"موضوع «{entity.Subject}» ثبت شد.",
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
            throw AppErrors.BadRequest("این درخواست دیگر قابل ویرایش نیست.");
        }

        var changed = new List<string>();

        if (request.CaseInfo is { } caseInput)
        {
            if (entity.Kind is not (RequestKind.Layeh or RequestKind.Dadkhast or RequestKind.Shekvaieh))
            {
                throw AppErrors.BadRequest("بخش اطلاعات پرونده برای این نوع درخواست تعریف نشده است.");
            }

            var info = entity.CaseInfo;
            if (info is null)
            {
                info = new RequestCaseInfo { RequestId = entity.Id };
                db.RequestCaseInfos.Add(info);
                entity.CaseInfo = info;
            }

            info.LookupMode = ParseEnum<CaseLookupMode>(caseInput.LookupMode, "نحوه واکشی پرونده");
            info.CaseNumber = Clean(caseInput.CaseNumber);
            info.CaseSubRow = Clean(caseInput.CaseSubRow);
            info.ArchiveNumber = Clean(caseInput.ArchiveNumber);
            info.Category = ParseEnum<CaseCategory>(caseInput.Category, "موضوع پرونده");
            info.ProvinceId = caseInput.ProvinceId;
            info.CityId = caseInput.CityId;
            info.CourtName = Clean(caseInput.CourtName);
            info.PoliceProvinceId = caseInput.PoliceProvinceId;
            info.PoliceCityId = caseInput.PoliceCityId;
            info.PoliceStation = Clean(caseInput.PoliceStation);
            info.UpdatedAt = DateTime.UtcNow;
            changed.Add("اطلاعات پرونده");
        }

        if (request.Parties is { } partiesInput)
        {
            if (entity.Kind is not (RequestKind.Dadkhast or RequestKind.Shekvaieh or RequestKind.Layeh or RequestKind.Ekharnameh))
            {
                throw AppErrors.BadRequest("بخش طرف‌های سند برای این نوع درخواست تعریف نشده است.");
            }

            db.RequestParties.RemoveRange(entity.Parties);
            entity.Parties.Clear();

            var sortOrder = 0;
            foreach (var item in partiesInput)
            {
                var role = ParseEnum<RequestPartyRole>(item.Role, "نقش طرف سند")
                    ?? throw AppErrors.BadRequest("نقش طرف سند را مشخص کنید.");
                var type = ParseEnum<RequestPartyType>(item.Type, "نوع طرف سند")
                    ?? throw AppErrors.BadRequest("نوع طرف سند را مشخص کنید.");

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
                    Job = Clean(item.Job),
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

            changed.Add("طرف‌های سند");
        }

        if (request.Agents is { } agentsInput)
        {
            db.RequestAgentPlaintiffs.RemoveRange(entity.Agents.SelectMany(a => a.Plaintiffs));
            db.RequestAgents.RemoveRange(entity.Agents);
            entity.Agents.Clear();

            var sortOrder = 0;
            foreach (var item in agentsInput)
            {
                var role = ParseEnum<RequestAgentRole>(item.Role, "نقش وکیل/نماینده")
                    ?? throw AppErrors.BadRequest("نقش وکیل، نماینده یا قیم را مشخص کنید.");

                var agent = new RequestAgent
                {
                    RequestId = entity.Id,
                    Role = role,
                    SortOrder = sortOrder++,
                    FirstName = Clean(item.FirstName),
                    LastName = Clean(item.LastName),
                    Job = Clean(item.Job),
                    NationalCode = Clean(item.NationalCode),
                    Mobile = Clean(item.Mobile),
                    LicenseNumber = Clean(item.LicenseNumber),
                    Relation = Clean(item.Relation),
                    ForAllPlaintiffs = item.ForAllPlaintiffs
                };

                var plaintiffCodes = (item.PlaintiffNationalCodes ?? [])
                    .Select(Clean)
                    .Where(code => !string.IsNullOrWhiteSpace(code))
                    .Distinct()
                    .ToList();

                foreach (var code in plaintiffCodes)
                {
                    agent.Plaintiffs.Add(new RequestAgentPlaintiff
                    {
                        AgentId = agent.Id,
                        NationalCode = code!
                    });
                }

                db.RequestAgents.Add(agent);
            }

            changed.Add("وکیل و نماینده");
        }

        if (request.Claims is { } claimsInput)
        {
            ReplaceClaims(entity, claimsInput);
            changed.Add("خواسته");
        }

        if (request.ComplaintSubjects is { } subjectsInput)
        {
            if (entity.Kind != RequestKind.Shekvaieh)
            {
                throw AppErrors.BadRequest("بخش موضوعات شکایت برای این نوع درخواست تعریف نشده است.");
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

            changed.Add("موضوعات شکایت");
        }

        if (changed.Count == 0)
        {
            throw AppErrors.BadRequest("داده‌ای برای ذخیره ارسال نشده است.");
        }

        entity.CurrentStep = Math.Max(entity.CurrentStep, 3);
        entity.UpdatedAt = DateTime.UtcNow;

        db.RequestEvents.Add(new RequestEvent
        {
            RequestId = entity.Id,
            Title = "ثبت اطلاعات درخواست",
            Description = $"موارد ثبت‌شده: {string.Join("، ", changed)}.",
            Actor = actorName
        });

        await db.SaveChangesAsync(cancellationToken);
        return await LoadDetailAsync(entity.Id, cancellationToken);
    }

    /// <summary>ذخیرهٔ فهرست خواسته‌ها بدون دست‌زدن به طرفین، نماینده‌ها یا مرحلهٔ جاری.</summary>
    public async Task<RequestDetailDto> SaveClaimsAsync(
        Guid id,
        SaveClaimsDto request,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var entity = await db.Requests
            .Include(r => r.Claims).ThenInclude(c => c.Documents)
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId, cancellationToken);

        if (entity is null)
        {
            throw AppErrors.NotFound();
        }

        if (entity.Status != RequestStatus.Draft && entity.Status != RequestStatus.NeedsRevision)
        {
            throw AppErrors.BadRequest("این درخواست دیگر قابل ویرایش نیست.");
        }

        ReplaceClaims(entity, request.Claims);
        entity.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(cancellationToken);
        return await LoadDetailAsync(entity.Id, cancellationToken);
    }

    private void ReplaceClaims(Request entity, List<SaveClaimDto> claimsInput)
    {
        db.RequestClaims.RemoveRange(entity.Claims);
        entity.Claims.Clear();

        var sortOrder = 0;
        foreach (var item in claimsInput)
        {
            var costType = ParseEnum<ClaimCostType>(item.CostType, "نوع هزینه") ?? ClaimCostType.Fixed;
            if (!item.IsFinancial && !item.IsProperty)
            {
                costType = ClaimCostType.None;
            }
            else if (!item.IsFinancial && item.IsProperty)
            {
                costType = ClaimCostType.RealEstate;
            }
            else if (item.IsFinancial && !item.IsProperty && costType is ClaimCostType.RealEstate or ClaimCostType.None)
            {
                costType = ClaimCostType.Fixed;
            }
            else if (item.IsFinancial && item.IsProperty && costType == ClaimCostType.None)
            {
                costType = ClaimCostType.Fixed;
            }

            var claim = new RequestClaim
            {
                RequestId = entity.Id,
                SortOrder = sortOrder++,
                Subject = Clean(item.Subject) ?? string.Empty,
                Description = Clean(item.Description),
                IsFinancial = item.IsFinancial,
                IsProperty = item.IsProperty,
                CostType = costType,
                Amount = item.IsFinancial || item.IsProperty ? item.Amount : null
            };

            var documentOrder = 0;
            var documentTitles = (item.Documents ?? [])
                .Select(Clean)
                .Where(title => !string.IsNullOrWhiteSpace(title))
                .Distinct();

            foreach (var title in documentTitles)
            {
                var safeTitle = title!;
                claim.Documents.Add(new RequestClaimDocument
                {
                    ClaimId = claim.Id,
                    SortOrder = documentOrder++,
                    Title = safeTitle.Length > 200 ? safeTitle[..200] : safeTitle
                });
            }

            db.RequestClaims.Add(claim);
        }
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
            throw AppErrors.BadRequest($"{label} معتبر نیست.");
        }

        return parsed;
    }

    public async Task<RequestDetailDto> PayAsync(
        Guid id,
        Guid userId,
        string? actorName,
        PayRequestDto? dispatch = null,
        CancellationToken cancellationToken = default)
    {
        var entity = await db.LoadDetailAsync(id, cancellationToken);

        if (entity is null)
        {
            throw AppErrors.NotFound();
        }

        if (!entity.IsPaid && entity.Status != RequestStatus.Draft && entity.Status != RequestStatus.AwaitingPayment)
        {
            throw AppErrors.BadRequest("این درخواست در وضعیت قابل پرداخت نیست.");
        }

        if (entity.UserId != userId)
        {
            throw AppErrors.Forbidden();
        }

        if (entity.IsPaid)
        {
            throw AppErrors.BadRequest("این درخواست قبلاً پرداخت شده است.");
        }

        ValidateReadyToSubmit(entity);

        var mode = NormalizeDispatchMode(dispatch?.DispatchMode);
        Guid? targetOfficeId = null;
        string? targetOfficeName = null;

        if (mode != "Auto")
        {
            if (dispatch?.OfficeId is null || dispatch.OfficeId == Guid.Empty)
            {
                throw AppErrors.BadRequest("دفتر قضایی مقصد را انتخاب کنید.");
            }

            var office = await db.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    u => u.Id == dispatch.OfficeId && u.Role == UserRole.OfficeManager,
                    cancellationToken);

            if (office is null)
            {
                throw AppErrors.BadRequest("دفتر قضایی انتخاب‌شده معتبر نیست.");
            }

            targetOfficeId = office.Id;
            targetOfficeName = $"{office.FirstName} {office.LastName}".Trim();
        }

        var paymentMethod = WalletService.NormalizePaymentMethod(dispatch?.PaymentMethod);
        if (paymentMethod == "Wallet")
        {
            await wallet.DebitInPlaceAsync(
                userId,
                entity.Amount,
                "ServiceFee",
                $"هزینهٔ خدمات {Labels.Kind(entity.Kind)} ({entity.TrackingCode})",
                entity.Id,
                cancellationToken);
        }

        var now = DateTime.UtcNow;
        var paymentMethodNote = paymentMethod == "Wallet" ? " از کیف پول" : " به‌صورت پرداخت مستقیم";
        entity.IsPaid = true;
        entity.PaidAt = now;
        entity.PaymentMethod = paymentMethod;
        entity.SubmittedAt ??= now;
        entity.Status = RequestStatus.AwaitingOffice;
        entity.CurrentStep = 6;
        entity.DispatchMode = mode;
        entity.TargetOfficeId = targetOfficeId;
        entity.IsUrgent = dispatch?.IsUrgent ?? false;
        entity.ReturnedFromOfficeName = null;
        entity.UpdatedAt = now;

        // وقتی شهروند دفتر مشخصی را انتخاب می‌کند، درخواست به‌جای استخر عمومی مستقیماً به کارتابل همان دفتر می‌رود.
        if (targetOfficeId is Guid assignedOfficeId)
        {
            entity.OfficeId = assignedOfficeId;
            entity.Status = RequestStatus.AcceptedByOffice;
            entity.AcceptedAt = now;
            entity.DueAt = now.Add(RequestDeadlines.For(entity.Kind, entity.IsUrgent));
        }

        db.RequestEvents.Add(new RequestEvent
        {
            RequestId = entity.Id,
            Title = "پرداخت هزینه خدمات",
            Description = targetOfficeName is null
                ? $"مبلغ {entity.Amount:N0} تومان{paymentMethodNote} پرداخت و درخواست به‌صورت خودکار به دفاتر قضایی ارسال شد."
                : $"مبلغ {entity.Amount:N0} تومان{paymentMethodNote} پرداخت و درخواست برای دفتر «{targetOfficeName}» ارسال و مستقیماً به کارتابل آن دفتر منتقل شد.",
            Actor = actorName
        });

        await db.SaveChangesAsync(cancellationToken);
        await notifications.NotifyCitizenRequestStatusAsync(
            entity.Id,
            Labels.Status(entity.Status),
            null,
            cancellationToken);
        return await LoadDetailAsync(entity.Id, cancellationToken);
    }

    private static string NormalizeDispatchMode(string? mode) =>
        mode?.Trim().ToLowerInvariant() switch
        {
            "list" => "List",
            "qr" => "Qr",
            _ => "Auto",
        };

    public async Task<RequestDetailDto> ResubmitAsync(Guid id, Guid userId, string? actorName, CancellationToken cancellationToken = default)
    {
        var entity = await db.Requests.FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId, cancellationToken);
        if (entity is null)
        {
            throw AppErrors.NotFound();
        }

        if (entity.Status != RequestStatus.NeedsRevision)
        {
            throw AppErrors.BadRequest("این درخواست در وضعیت نیازمند ویرایش نیست.");
        }

        if (entity.Kind != RequestKind.Layeh &&
            (string.IsNullOrWhiteSpace(entity.Subject) || string.IsNullOrWhiteSpace(entity.Content)))
        {
            throw AppErrors.BadRequest("موضوع و محتوای درخواست را تکمیل کنید.");
        }

        entity.Status = RequestStatus.Revised;
        entity.CurrentStep = 6;
        entity.UpdatedAt = DateTime.UtcNow;
        db.RequestEvents.Add(new RequestEvent
        {
            RequestId = entity.Id,
            Title = "ارسال مجدد پس از ویرایش",
            Description = "اطلاعات درخواست توسط متقاضی اصلاح و برای بازبینی مجدد به دفتر ارسال شد.",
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

    /// <summary>تأیید نهایی پیش‌نویس توسط شهروند پیش از پرداخت هزینه دادرسی.</summary>
    public async Task<RequestDetailDto> ApproveDraftAsync(Guid id, Guid userId, string? actorName, CancellationToken cancellationToken = default)
    {
        var entity = await db.Requests.FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId, cancellationToken);
        if (entity is null)
        {
            throw AppErrors.NotFound();
        }

        if (entity.Status != RequestStatus.AwaitingCourtFee)
        {
            throw AppErrors.BadRequest("تأیید پیش‌نویس فقط در مرحلهٔ پرداخت هزینه دادرسی امکان‌پذیر است.");
        }

        if (string.IsNullOrWhiteSpace(entity.DraftDocumentUrl))
        {
            throw AppErrors.BadRequest("پیش‌نویسی برای تأیید ارسال نشده است.");
        }

        if (entity.DraftApprovedAt is null)
        {
            entity.DraftApprovedAt = DateTime.UtcNow;
            entity.UpdatedAt = DateTime.UtcNow;
            db.RequestEvents.Add(new RequestEvent
            {
                RequestId = entity.Id,
                Title = "تأیید پیش‌نویس توسط شهروند",
                Description = "شهروند پیش‌نویس را بررسی و صحت اطلاعات آن را تأیید کرد.",
                Actor = actorName
            });
            await db.SaveChangesAsync(cancellationToken);
        }

        return await LoadDetailAsync(entity.Id, cancellationToken);
    }

    /// <summary>ثبت کد پیامکی امضا توسط شهروند تا مدیر دفتر آن را در سخا وارد کند.</summary>
    public async Task<RequestDetailDto> SubmitSignatureCodeAsync(Guid id, string? code, Guid userId, string? actorName, CancellationToken cancellationToken = default)
    {
        var entity = await db.Requests.FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId, cancellationToken);
        if (entity is null)
        {
            throw AppErrors.NotFound();
        }

        if (entity.Status != RequestStatus.AwaitingSignature && entity.Status != RequestStatus.PaymentConfirmed)
        {
            throw AppErrors.BadRequest("ثبت کد امضا فقط در مرحلهٔ امضا امکان‌پذیر است.");
        }

        var value = code?.Trim();
        if (string.IsNullOrWhiteSpace(value))
        {
            throw AppErrors.BadRequest("کد پیامکی امضا را وارد کنید.");
        }

        if (value.Length > 50)
        {
            throw AppErrors.BadRequest("کد امضا حداکثر ۵۰ نویسه است.");
        }

        entity.SignatureCode = value;
        entity.SignatureCodeSubmittedAt = DateTime.UtcNow;
        entity.UpdatedAt = DateTime.UtcNow;
        db.RequestEvents.Add(new RequestEvent
        {
            RequestId = entity.Id,
            Title = "ثبت کد پیامکی امضا",
            Description = "شهروند کد پیامکی امضا را در سامانه ثبت کرد تا دفتر قضایی آن را در سخا وارد کند.",
            Actor = actorName,
            CreatedAt = DateTime.UtcNow
        });

        await db.SaveChangesAsync(cancellationToken);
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
            throw AppErrors.BadRequest("این تیکت بسته شده است و امکان ارسال پیام ندارد.");
        }

        var body = input.Body?.Trim() ?? string.Empty;
        var attachmentIds = input.AttachmentIds?.Distinct().ToList() ?? [];
        if (body.Length == 0 && attachmentIds.Count == 0)
        {
            throw AppErrors.BadRequest("متن پیام یا حداقل یک فایل را وارد کنید.");
        }

        var attachments = attachmentIds.Count == 0
            ? new List<Attachment>()
            : await db.Attachments
                .Where(a => a.UserId == userId && attachmentIds.Contains(a.Id))
                .ToListAsync(cancellationToken);

        if (attachments.Count != attachmentIds.Count)
        {
            throw AppErrors.BadRequest("برخی از فایل‌های انتخاب‌شده معتبر نیستند.");
        }

        var message = new TicketMessage
        {
            TicketId = ticket.Id,
            Author = TicketAuthor.Citizen,
            AuthorId = userId,
            AuthorName = actorName ?? "درخواست‌دهنده",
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

        var paymentCode = input.PaymentCode?.Trim();
        if (!string.IsNullOrEmpty(paymentCode))
        {
            if (paymentCode.Length > 50)
            {
                throw AppErrors.BadRequest("شناسه پرداخت حداکثر ۵۰ نویسه است.");
            }

            request.CourtFeePaymentCode = paymentCode;
            if (!description.Contains(paymentCode, StringComparison.Ordinal))
            {
                description = $"شناسه پرداخت: {paymentCode}\n\n{description}";
            }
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
            DueAt = DateTime.UtcNow.Add(RequestDeadlines.OfficeResponse),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        var attachmentIds = input.AttachmentIds?.Distinct().ToList() ?? [];
        var attachments = attachmentIds.Count == 0
            ? new List<Attachment>()
            : await db.Attachments
                .Where(a => a.UserId == userId && attachmentIds.Contains(a.Id))
                .ToListAsync(cancellationToken);

        if (attachments.Count != attachmentIds.Count)
        {
            throw AppErrors.BadRequest("برخی از فایل‌های پیوست یافت نشدند.");
        }

        var message = new TicketMessage
        {
            TicketId = ticket.Id,
            Author = TicketAuthor.Citizen,
            AuthorId = userId,
            AuthorName = actorName ?? "درخواست‌دهنده",
            Body = description,
            CreatedAt = DateTime.UtcNow
        };
        ticket.Messages.Add(message);
        foreach (var attachment in attachments)
        {
            db.TicketMessageAttachments.Add(new TicketMessageAttachment
            {
                TicketMessageId = message.Id,
                AttachmentId = attachment.Id
            });
        }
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

    /// <summary>
    /// شهروند انجام پرداخت هزینه دادرسی را اعلام می‌کند؛ تیکت ثبت و پرونده مستقیماً برای امضا آماده می‌شود.
    /// </summary>
    public async Task<RequestDetailDto> AnnounceCourtFeePaymentAsync(Guid id, Guid userId, string? actorName, CancellationToken cancellationToken = default)
    {
        var request = await db.Requests.FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId, cancellationToken);
        if (request is null)
        {
            throw AppErrors.NotFound();
        }

        if (request.Status != RequestStatus.AwaitingCourtFee)
        {
            throw AppErrors.BadRequest("این درخواست در مرحلهٔ پرداخت هزینه دادرسی نیست.");
        }

        if (!string.IsNullOrWhiteSpace(request.DraftDocumentUrl) && request.DraftApprovedAt is null)
        {
            throw AppErrors.BadRequest("پیش از اعلام پرداخت، پیش‌نویس را تأیید کنید.");
        }

        var paymentCode = request.CourtFeePaymentCode?.Trim();
        var description =
            $"پرداخت هزینه دادرسی پرونده {request.TrackingCode} انجام شد." +
            (string.IsNullOrEmpty(paymentCode) ? string.Empty : $"\nشناسه پرداخت: {paymentCode}");

        await CreateTicketAsync(
            id,
            new CreateCitizenTicketDto("تکمیل پرداخت", "اعلام پرداخت هزینه دادرسی", description, paymentCode, []),
            userId,
            actorName,
            cancellationToken);

        request.Status = RequestStatus.AwaitingSignature;
        request.CurrentStep = 8;
        request.UpdatedAt = DateTime.UtcNow;
        db.RequestEvents.Add(new RequestEvent
        {
            RequestId = request.Id,
            Title = "اعلام پرداخت هزینه دادرسی",
            Description = "شهروند پرداخت هزینه دادرسی را اعلام کرد و سند برای امضا آماده شد.",
            Actor = actorName,
            CreatedAt = DateTime.UtcNow
        });

        await db.SaveChangesAsync(cancellationToken);
        await SignaturePlanner.GenerateAsync(db, request.Id, cancellationToken);
        await notifications.NotifyCitizenRequestStatusAsync(
            request.Id,
            Labels.Status(RequestStatus.AwaitingSignature),
            null,
            cancellationToken);

        return await LoadDetailAsync(id, cancellationToken);
    }

    /// <summary>
    /// تیکت‌هایی که آخرین پیامشان از دفتر است؛ همین‌ها در سامانه برای شهروند هشدار داده می‌شوند.
    /// </summary>
    public async Task<CitizenTicketAlertsDto> GetTicketAlertsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var tickets = await db.OfficeTickets
            .Where(t => t.CitizenId == userId && t.Status != TicketStatus.Closed)
            .Include(t => t.Request)
            .Include(t => t.Messages)
            .OrderByDescending(t => t.UpdatedAt)
            .Take(30)
            .ToListAsync(cancellationToken);

        var items = new List<CitizenTicketAlertDto>();
        foreach (var ticket in tickets)
        {
            var lastMessage = ticket.Messages
                .OrderBy(m => m.CreatedAt)
                .ThenBy(m => m.Id)
                .LastOrDefault();

            if (lastMessage?.Author != TicketAuthor.Office)
            {
                continue;
            }

            var body = (lastMessage.Body ?? string.Empty).Trim();
            if (body.Length > 140)
            {
                body = body[..140] + "…";
            }

            items.Add(new CitizenTicketAlertDto(
                ticket.RequestId,
                ticket.Request?.TrackingCode ?? string.Empty,
                ticket.Request is null ? string.Empty : Labels.Kind(ticket.Request.Kind),
                ticket.Request is null ? 5 : Math.Max(5, Labels.CurrentStep(ticket.Request.Status)),
                ticket.Id,
                ticket.Code,
                ticket.Subject,
                ticket.Category,
                body,
                ticket.UpdatedAt));
        }

        return new CitizenTicketAlertsDto(items.Count, items);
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
        // در لایحه، موضوع و متن اختیاری‌اند؛ اطلاعات پرونده اجباری است.
        if (request.Kind != RequestKind.Layeh &&
            (string.IsNullOrWhiteSpace(request.Subject) || string.IsNullOrWhiteSpace(request.Content)))
        {
            throw AppErrors.BadRequest("موضوع و محتوای درخواست را تکمیل کنید.");
        }

        if (request.Kind != RequestKind.Layeh &&
            !request.Parties.Any(p => p.Role == RequestPartyRole.Plaintiff))
        {
            throw AppErrors.BadRequest("حداقل یک خواهان برای درخواست ثبت کنید.");
        }

        if (request.Kind == RequestKind.Dadkhast &&
            !request.Claims.Any(c => !string.IsNullOrWhiteSpace(c.Subject)))
        {
            throw AppErrors.BadRequest("حداقل یک خواسته برای دادخواست ثبت کنید.");
        }

        if (request.Kind == RequestKind.Shekvaieh &&
            !request.ComplaintSubjects.Any(c => !string.IsNullOrWhiteSpace(c.Subject)))
        {
            throw AppErrors.BadRequest("حداقل یک موضوع شکایت ثبت کنید.");
        }

        var info = request.CaseInfo;

        switch (request.Kind)
        {
            case RequestKind.Layeh:
            {
                if (info is null || info.LookupMode is null)
                {
                    throw AppErrors.BadRequest("اطلاعات پرونده‌ی مرتبط را تکمیل کنید.");
                }

                if (info.LookupMode == CaseLookupMode.FileNumber &&
                    (string.IsNullOrWhiteSpace(info.CaseNumber) || string.IsNullOrWhiteSpace(info.CaseSubRow)))
                {
                    throw AppErrors.BadRequest("شماره پرونده و ردیف فرعی الزامی است.");
                }

                if (info.LookupMode == CaseLookupMode.ArchiveNumber && string.IsNullOrWhiteSpace(info.ArchiveNumber))
                {
                    throw AppErrors.BadRequest("شماره بایگانی الزامی است.");
                }

                if (info.ProvinceId is null || info.CityId is null || string.IsNullOrWhiteSpace(info.CourtName))
                {
                    throw AppErrors.BadRequest("استان، شهر و مرجع قضایی پرونده را انتخاب کنید.");
                }

                if (!request.Attachments.Any(a =>
                        a.Attachment is not null &&
                        (a.Attachment.Title ?? string.Empty).Trim() == "رای دادگاه"))
                {
                    throw AppErrors.BadRequest("مدرک «رای دادگاه» را در ضمائم بارگذاری کنید.");
                }

                break;
            }

            case RequestKind.Dadkhast:
            {
                if (!request.Parties.Any(p => p.Role == RequestPartyRole.Defendant))
                {
                    throw AppErrors.BadRequest("حداقل یک خوانده برای دادخواست ثبت کنید.");
                }

                break;
            }

            case RequestKind.Shekvaieh:
            {
                if (!request.Parties.Any(p => p.Role == RequestPartyRole.Defendant))
                {
                    throw AppErrors.BadRequest("حداقل یک مشتکی‌عنه برای شکواییه ثبت کنید.");
                }

                break;
            }

            case RequestKind.Ekharnameh:
            {
                if (!request.Parties.Any(p => p.Role == RequestPartyRole.Defendant))
                {
                    throw AppErrors.BadRequest("حداقل یک مخاطب برای اظهارنامه ثبت کنید.");
                }

                break;
            }
        }

        var requiredTitles = Mapping.ParseTitles(request.RequiredDocumentsJson);
        foreach (var title in requiredTitles)
        {
            if (!request.Attachments.Any(a =>
                    a.Attachment is not null &&
                    string.Equals((a.Attachment.Title ?? string.Empty).Trim(), title, StringComparison.Ordinal)))
            {
                throw AppErrors.BadRequest($"مدرک «{title}» را در ضمائم بارگذاری کنید.");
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
