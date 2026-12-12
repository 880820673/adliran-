using System.Globalization;
using AdlIran.Application.Abstractions;
using AdlIran.Application.Common;
using AdlIran.Application.Contracts;
using AdlIran.Domain;
using Microsoft.EntityFrameworkCore;

namespace AdlIran.Application.Services;

public class OfficeService(IApplicationDbContext db, BaleNotificationService notifications)
{
    private const string OfficeCode = "4448";

    public async Task<OfficeSummaryDto> GetSummaryAsync(bool isManager, Guid officeId, CancellationToken cancellationToken = default)
    {
        EnsureManager(isManager);

        var now = DateTime.UtcNow;

        var poolCount = await db.Requests.CountAsync(r =>
            r.Status == RequestStatus.AwaitingOffice &&
            r.OfficeId == null &&
            (r.TargetOfficeId == null || r.TargetOfficeId == officeId), cancellationToken);

        var mine = await db.Requests
            .Where(r => r.OfficeId == officeId &&
                        r.Status != RequestStatus.Completed &&
                        r.Status != RequestStatus.Archived)
            .Select(r => new { r.Status, r.DueAt })
            .ToListAsync(cancellationToken);

        var completedCount = await db.Requests.CountAsync(r =>
            r.OfficeId == officeId &&
            (r.Status == RequestStatus.Completed || r.Status == RequestStatus.Archived), cancellationToken);

        var tickets = await db.OfficeTickets
            .Where(t => t.OfficeId == officeId)
            .Select(t => new
            {
                t.Status,
                LastAuthor = t.Messages
                    .OrderByDescending(m => m.CreatedAt)
                    .ThenByDescending(m => m.Id)
                    .Select(m => (TicketAuthor?)m.Author)
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        var ticketsCount = tickets.Count(t => t.Status != TicketStatus.Closed);
        var newTickets = tickets.Count(t =>
            t.Status != TicketStatus.Closed && t.LastAuthor == TicketAuthor.Citizen);
        var dueSoon = mine.Count(r => r.DueAt != null && r.DueAt <= now.AddHours(8));

        var officeCode = await db.Users
            .AsNoTracking()
            .Where(u => u.Id == officeId)
            .Select(u => u.OfficeCode)
            .FirstOrDefaultAsync(cancellationToken);

        return new OfficeSummaryDto(
            "دفتر قضایی مرکزی",
            string.IsNullOrWhiteSpace(officeCode) ? OfficeCode : officeCode!,
            poolCount,
            mine.Count,
            completedCount,
            ticketsCount,
            newTickets,
            newTickets,
            dueSoon,
            21.7,
            11,
            "برنزی",
            dueSoon > 0 ? $"{dueSoon} مرحله در خطر دیر شدن" : "عملکرد مطلوب");
    }

    public async Task<List<RequestSummaryDto>> GetRequestsAsync(
        bool isManager,
        Guid officeId,
        string scope = "mine",
        string? search = null,
        string? kind = null,
        string? status = null,
        string assignee = "me",
        CancellationToken cancellationToken = default)
    {
        EnsureManager(isManager);

        var query = db.Requests
            .Include(r => r.User)
            .Include(r => r.Office)
            .Include(r => r.RequestContacts).ThenInclude(rc => rc.Contact)
            .Include(r => r.Attachments).ThenInclude(a => a.Attachment)
            .Include(r => r.Tickets)
            .AsQueryable();

        query = scope switch
        {
            "pool" => query.Where(r =>
                r.Status == RequestStatus.AwaitingOffice &&
                r.OfficeId == null &&
                (r.TargetOfficeId == null || r.TargetOfficeId == officeId)),
            "completed" => query.Where(r => r.OfficeId == officeId &&
                                            (r.Status == RequestStatus.Completed || r.Status == RequestStatus.Archived)),
            "all" => query.Where(r =>
                r.OfficeId == officeId ||
                (r.OfficeId == null && (r.TargetOfficeId == null || r.TargetOfficeId == officeId))),
            _ => assignee == "none"
                ? query.Where(r =>
                    r.OfficeId == null &&
                    r.Status == RequestStatus.AwaitingOffice &&
                    (r.TargetOfficeId == null || r.TargetOfficeId == officeId))
                : assignee == "all"
                    ? query.Where(r =>
                        r.OfficeId == officeId ||
                        (r.OfficeId == null && (r.TargetOfficeId == null || r.TargetOfficeId == officeId)))
                    : query.Where(r => r.OfficeId == officeId &&
                                       r.Status != RequestStatus.Completed &&
                                       r.Status != RequestStatus.Archived),
        };

        if (!string.IsNullOrWhiteSpace(kind) && Enum.TryParse<RequestKind>(kind, true, out var parsedKind))
        {
            query = query.Where(r => r.Kind == parsedKind);
        }

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<RequestStatus>(status, true, out var parsedStatus))
        {
            query = query.Where(r => r.Status == parsedStatus);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(r =>
                r.TrackingCode.Contains(term) ||
                (r.Subject != null && r.Subject.Contains(term)) ||
                (r.User != null && (r.User.FirstName.Contains(term) ||
                                    r.User.LastName.Contains(term) ||
                                    r.User.Mobile.Contains(term))));
        }

        var requests = await query
            .OrderByDescending(r => r.SubmittedAt ?? r.UpdatedAt)
            .ToListAsync(cancellationToken);

        return requests.Select(r => r.ToSummary()).ToList();
    }

    public async Task<RequestDetailDto> GetRequestAsync(
        Guid id,
        bool isManager,
        Guid officeId,
        CancellationToken cancellationToken = default)
    {
        EnsureManager(isManager);

        var entity = await db.LoadDetailAsync(id, cancellationToken);
        if (entity is null)
        {
            throw AppErrors.NotFound();
        }

        // درخواستی که برای دفتر مشخصی ارسال شده، پیش از پذیرش فقط برای همان دفتر قابل مشاهده است.
        if (entity.OfficeId is null &&
            entity.TargetOfficeId is not null &&
            entity.TargetOfficeId != officeId)
        {
            throw AppErrors.Forbidden();
        }

        return entity.ToDetail();
    }

    /// <summary>فهرست دفاتر قضایی فعال برای انتخاب هنگام ارسال درخواست.</summary>
    public async Task<List<OfficeOptionDto>> GetActiveOfficesAsync(CancellationToken cancellationToken = default)
    {
        var offices = await db.Users
            .AsNoTracking()
            .Where(u => u.Role == UserRole.OfficeManager)
            .Include(u => u.Province)
            .Include(u => u.City)
            .OrderBy(u => u.ProvinceId)
            .ThenBy(u => u.FirstName)
            .ToListAsync(cancellationToken);

        return offices
            .Select(office => new OfficeOptionDto(
                office.Id,
                $"{office.FirstName} {office.LastName}".Trim(),
                office.Province?.Name,
                office.City?.Name,
                office.Mobile,
                office.OfficeCode))
            .ToList();
    }

    public async Task<RequestDetailDto> ClaimAsync(Guid id, bool isManager, Guid officeId, string? actorName, CancellationToken cancellationToken = default)
    {
        EnsureManager(isManager);

        var entity = await db.Requests.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (entity is null)
        {
            throw AppErrors.NotFound();
        }

        if (entity.OfficeId != null)
        {
            throw AppErrors.BadRequest("این درخواست قبلاً توسط دفتر دیگری پذیرفته شده است.");
        }

        if (entity.TargetOfficeId is not null && entity.TargetOfficeId != officeId)
        {
            throw AppErrors.BadRequest("این درخواست برای دفتر دیگری ارسال شده است.");
        }

        if (entity.Status != RequestStatus.AwaitingOffice)
        {
            throw AppErrors.BadRequest("این درخواست در استخر درخواست‌های باز نیست.");
        }

        entity.OfficeId = officeId;
        entity.Status = RequestStatus.AcceptedByOffice;
        entity.AcceptedAt = DateTime.UtcNow;
        entity.DueAt = DateTime.UtcNow.AddHours(48);
        entity.CurrentStep = 6;
        entity.UpdatedAt = DateTime.UtcNow;
        db.RequestEvents.Add(new RequestEvent
        {
            RequestId = entity.Id,
            Title = "پذیرش درخواست توسط دفتر",
            Description = "درخواست از استخر درخواست‌های باز برداشته و به کارتابل دفتر منتقل شد.",
            Actor = actorName
        });

        await db.SaveChangesAsync(cancellationToken);
        await notifications.NotifyCitizenRequestStatusAsync(
            entity.Id,
            Labels.Status(RequestStatus.AcceptedByOffice),
            null,
            cancellationToken);
        return await LoadDetailAsync(id, cancellationToken);
    }

    public async Task<RequestDetailDto> RequestRevisionAsync(Guid id, RevisionDto request, bool isManager, Guid officeId, string? actorName, CancellationToken cancellationToken = default)
    {
        EnsureManager(isManager);

        if (string.IsNullOrWhiteSpace(request.Note))
        {
            throw AppErrors.BadRequest("توضیح موارد نیازمند اصلاح الزامی است.");
        }

        var entity = await db.Requests.FirstOrDefaultAsync(r => r.Id == id && r.OfficeId == officeId, cancellationToken);
        if (entity is null)
        {
            throw AppErrors.NotFound();
        }

        entity.Status = RequestStatus.NeedsRevision;
        entity.RevisionNote = request.Note.Trim();
        entity.ReviewNote = request.Note.Trim();
        entity.CurrentStep = 3;
        entity.DueAt = DateTime.UtcNow.AddHours(48);
        entity.UpdatedAt = DateTime.UtcNow;
        db.RequestEvents.Add(new RequestEvent
        {
            RequestId = entity.Id,
            Title = "اعلام نیازمند اصلاح",
            Description = request.Note.Trim(),
            Actor = actorName
        });

        var ticket = new OfficeTicket
        {
            RequestId = entity.Id,
            OfficeId = officeId,
            CitizenId = entity.UserId,
            Category = Labels.TicketCategories[0],
            Subject = "نیازمند اصلاح اطلاعات درخواست",
            Description = request.Note.Trim(),
            Status = TicketStatus.InProgress,
            Code = await GenerateTicketCodeAsync(cancellationToken),
            DueAt = DateTime.UtcNow.AddHours(48),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        ticket.Messages.Add(new TicketMessage
        {
            TicketId = ticket.Id,
            Author = TicketAuthor.Office,
            AuthorId = officeId,
            AuthorName = actorName ?? "دفتر قضایی",
            Body = request.Note.Trim(),
            CreatedAt = DateTime.UtcNow
        });
        db.OfficeTickets.Add(ticket);

        await db.SaveChangesAsync(cancellationToken);
        await notifications.NotifyCitizenRequestStatusAsync(
            entity.Id,
            Labels.Status(RequestStatus.NeedsRevision),
            request.Note.Trim(),
            cancellationToken);
        return await LoadDetailAsync(id, cancellationToken);
    }

    public async Task<RequestDetailDto> RejectAsync(Guid id, RejectDto request, bool isManager, Guid officeId, string? actorName, CancellationToken cancellationToken = default)
    {
        EnsureManager(isManager);

        var entity = await db.Requests.FirstOrDefaultAsync(r => r.Id == id && r.OfficeId == officeId, cancellationToken);
        if (entity is null)
        {
            throw AppErrors.NotFound();
        }

        entity.Status = RequestStatus.Rejected;
        entity.ReviewNote = request.Note;
        entity.UpdatedAt = DateTime.UtcNow;
        db.RequestEvents.Add(new RequestEvent
        {
            RequestId = entity.Id,
            Title = "رد درخواست در دفتر قضایی",
            Description = string.IsNullOrWhiteSpace(request.Note) ? "درخواست توسط دفتر رد شد." : request.Note.Trim(),
            Actor = actorName
        });

        await db.SaveChangesAsync(cancellationToken);
        await notifications.NotifyCitizenRequestStatusAsync(
            entity.Id,
            Labels.Status(RequestStatus.Rejected),
            request.Note,
            cancellationToken);
        return await LoadDetailAsync(id, cancellationToken);
    }

    public async Task<RequestDetailDto> ConfirmPaymentAsync(Guid id, bool isManager, Guid officeId, string? actorName, CancellationToken cancellationToken = default)
    {
        EnsureManager(isManager);

        var entity = await db.Requests.FirstOrDefaultAsync(r => r.Id == id && r.OfficeId == officeId, cancellationToken);
        if (entity is null)
        {
            throw AppErrors.NotFound();
        }

        if (!entity.IsPaid)
        {
            throw AppErrors.BadRequest("پرداختی برای این درخواست ثبت نشده است.");
        }

        entity.Status = RequestStatus.AwaitingCourtFee;
        entity.CurrentStep = 7;
        entity.UpdatedAt = DateTime.UtcNow;
        db.RequestEvents.Add(new RequestEvent
        {
            RequestId = entity.Id,
            Title = "تأیید پرداخت",
            Description = "پرداخت هزینه خدمات توسط دفتر تأیید شد و درخواست برای پرداخت هزینه دادرسی آماده است.",
            Actor = actorName
        });

        await db.SaveChangesAsync(cancellationToken);
        await notifications.NotifyCitizenRequestStatusAsync(
            entity.Id,
            Labels.Status(RequestStatus.AwaitingCourtFee),
            null,
            cancellationToken);
        return await LoadDetailAsync(id, cancellationToken);
    }

    /// <summary>
    /// مدیر دفتر شناسه پرداخت هزینه دادرسی را ثبت می‌کند و همان شناسه در تیکت برای شهروند ارسال می‌شود.
    /// </summary>
    public async Task<RequestDetailDto> SetCourtFeePaymentCodeAsync(
        Guid id,
        string? code,
        bool isManager,
        Guid officeId,
        string? actorName,
        CancellationToken cancellationToken = default)
    {
        EnsureManager(isManager);

        var entity = await db.Requests.FirstOrDefaultAsync(r => r.Id == id && r.OfficeId == officeId, cancellationToken);
        if (entity is null)
        {
            throw AppErrors.NotFound();
        }

        var paymentCode = code?.Trim();
        if (string.IsNullOrEmpty(paymentCode))
        {
            throw AppErrors.BadRequest("شناسه پرداخت را وارد کنید.");
        }

        if (paymentCode.Length > 50)
        {
            throw AppErrors.BadRequest("شناسه پرداخت حداکثر ۵۰ نویسه است.");
        }

        entity.CourtFeePaymentCode = paymentCode;
        entity.UpdatedAt = DateTime.UtcNow;

        var body =
            $"شناسه پرداخت هزینه دادرسی پرونده {entity.TrackingCode}: {paymentCode}\n\n" +
            "این شناسه را در سامانه آپ وارد و هزینه دادرسی را پرداخت کنید. پس از پرداخت، رسید را در همین تیکت پیوست کنید.";

        var ticket = await db.OfficeTickets
            .Where(t => t.RequestId == entity.Id && t.Category == "تکمیل پرداخت")
            .OrderByDescending(t => t.UpdatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (ticket is null)
        {
            ticket = new OfficeTicket
            {
                Code = await GenerateTicketCodeAsync(cancellationToken),
                RequestId = entity.Id,
                OfficeId = officeId,
                CitizenId = entity.UserId,
                Category = "تکمیل پرداخت",
                Subject = "اعلام شناسه پرداخت هزینه دادرسی",
                Description = body,
                Status = TicketStatus.Answered,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            ticket.Messages.Add(new TicketMessage
            {
                TicketId = ticket.Id,
                Author = TicketAuthor.Office,
                AuthorId = officeId,
                AuthorName = actorName ?? "دفتر قضایی",
                Body = body,
                CreatedAt = DateTime.UtcNow
            });
            db.OfficeTickets.Add(ticket);
        }
        else
        {
            ticket.Status = ticket.Status == TicketStatus.Closed ? TicketStatus.Answered : ticket.Status;
            ticket.UpdatedAt = DateTime.UtcNow;
            db.TicketMessages.Add(new TicketMessage
            {
                TicketId = ticket.Id,
                Author = TicketAuthor.Office,
                AuthorId = officeId,
                AuthorName = actorName ?? "دفتر قضایی",
                Body = body,
                CreatedAt = DateTime.UtcNow
            });
        }

        db.RequestEvents.Add(new RequestEvent
        {
            RequestId = entity.Id,
            Title = "ثبت شناسه پرداخت هزینه دادرسی",
            Description = $"شناسه پرداخت هزینه دادرسی ثبت و از طریق تیکت برای شهروند ارسال شد: {paymentCode}",
            Actor = actorName
        });

        await db.SaveChangesAsync(cancellationToken);
        await notifications.NotifyCitizenNewTicketAsync(ticket.Id, cancellationToken);
        await notifications.NotifyCitizenRequestStatusAsync(
            entity.Id,
            Labels.Status(entity.Status),
            $"شناسه پرداخت هزینه دادرسی: {paymentCode}",
            cancellationToken);
        return await LoadDetailAsync(id, cancellationToken);
    }

    public async Task<RequestDetailDto> ConfirmCourtFeeAsync(Guid id, bool isManager, Guid officeId, string? actorName, CancellationToken cancellationToken = default)
    {
        EnsureManager(isManager);

        var entity = await db.Requests.FirstOrDefaultAsync(r => r.Id == id && r.OfficeId == officeId, cancellationToken);
        if (entity is null)
        {
            throw AppErrors.NotFound();
        }

        if (entity.Status != RequestStatus.AwaitingCourtFee)
        {
            throw AppErrors.BadRequest("این درخواست در وضعیت انتظار پرداخت هزینه دادرسی نیست.");
        }

        entity.Status = RequestStatus.AwaitingSignature;
        entity.CurrentStep = 8;
        entity.UpdatedAt = DateTime.UtcNow;
        db.RequestEvents.Add(new RequestEvent
        {
            RequestId = entity.Id,
            Title = "تأیید پرداخت هزینه دادرسی",
            Description = "مدیر دفتر پرداخت هزینه دادرسی را تأیید کرد و سند برای امضا آماده شد.",
            Actor = actorName
        });

        await db.SaveChangesAsync(cancellationToken);
        await GenerateSignaturesAsync(entity.Id, cancellationToken);
        await notifications.NotifyCitizenRequestStatusAsync(
            entity.Id,
            Labels.Status(RequestStatus.AwaitingSignature),
            null,
            cancellationToken);
        return await LoadDetailAsync(id, cancellationToken);
    }

    public async Task<RequestDetailDto> ConfirmSignatureAsync(
        Guid id,
        Guid? signatureId,
        string? signatureCode,
        string? finalDocumentUrl,
        string? finalDocumentName,
        string? finalDocumentCode,
        bool isManager,
        Guid officeId,
        string? actorName,
        CancellationToken cancellationToken = default)
    {
        EnsureManager(isManager);

        var code = signatureCode?.Trim();
        if (string.IsNullOrWhiteSpace(code))
        {
            throw AppErrors.BadRequest("رمز تأیید امضا الزامی است.");
        }

        var entity = await db.Requests.FirstOrDefaultAsync(r => r.Id == id && r.OfficeId == officeId, cancellationToken);
        if (entity is null)
        {
            throw AppErrors.NotFound();
        }

        if (entity.Status != RequestStatus.AwaitingSignature && entity.Status != RequestStatus.PaymentConfirmed)
        {
            throw AppErrors.BadRequest("این درخواست در وضعیت انتظار امضا نیست.");
        }

        await GenerateSignaturesAsync(entity.Id, cancellationToken);

        var signatures = await db.RequestSignatures
            .Where(s => s.RequestId == entity.Id)
            .OrderBy(s => s.SortOrder)
            .ToListAsync(cancellationToken);

        RequestSignature? target = null;
        if (signatures.Count > 0)
        {
            if (signatureId is not null)
            {
                target = signatures.FirstOrDefault(s => s.Id == signatureId);
                if (target is null)
                {
                    throw AppErrors.NotFound();
                }
            }
            else
            {
                var pending = signatures.Where(s => !s.IsSigned).ToList();
                if (pending.Count != 1)
                {
                    throw AppErrors.BadRequest("لطفاً امضاکننده را انتخاب کنید.");
                }
                target = pending[0];
            }

            if (target.IsSigned)
            {
                throw AppErrors.BadRequest("این امضا قبلاً تأیید شده است.");
            }
        }

        var now = DateTime.UtcNow;
        var allSigned = true;
        string body;
        string eventDescription;

        if (target is not null)
        {
            target.IsSigned = true;
            target.Code = code;
            target.SignedAt = now;

            allSigned = signatures.All(s => s.IsSigned);
            eventDescription = $"امضای {target.SignerName} ({target.SignerRoleLabel}) تأیید شد.";
            body =
                $"رمز تأیید امضای {target.SignerName} ({target.SignerRoleLabel}): {code}\n\n" +
                (allSigned
                    ? "همهٔ امضاکنندگان تأیید شدند و پرونده نهایی شد."
                    : "این امضا تأیید شد. لطفاً امضای سایر امضاکنندگان را نیز تکمیل کنید.");
        }
        else
        {
            eventDescription = "مدیر دفتر امضای سند را در سامانه قوه قضاییه تأیید و رمز تأیید امضا را از طریق تیکت اعلام کرد.";
            body =
                $"رمز تأیید امضا: {code}\n\n" +
                "امضای الکترونیکی شما در سامانه قوه قضاییه تأیید و پرونده نهایی شد.";
        }

        if (allSigned)
        {
            var documentUrl = finalDocumentUrl?.Trim();
            var documentCode = finalDocumentCode?.Trim();
            if (string.IsNullOrWhiteSpace(documentUrl) || string.IsNullOrWhiteSpace(documentCode))
            {
                throw AppErrors.BadRequest("برای تأیید نهایی، بارگذاری سند قضایی و ثبت کد رهگیری سند الزامی است.");
            }

            entity.FinalDocumentUrl = documentUrl;
            entity.FinalDocumentName = string.IsNullOrWhiteSpace(finalDocumentName) ? null : finalDocumentName.Trim();
            entity.FinalDocumentCode = documentCode;
            entity.FinalDocumentUploadedAt = now;
            entity.Status = RequestStatus.Completed;
            entity.SignedAt = now;
            entity.CurrentStep = 9;

            body += $"\n\nکد رهگیری سند قضایی: {documentCode}\nسند قضایی صادرشده از همین پرونده قابل مشاهده و دانلود است.";
            eventDescription += " سند قضایی با کد رهگیری ثبت و برای شهروند قابل دریافت شد.";
        }
        entity.UpdatedAt = now;

        var ticket = await db.OfficeTickets
            .Where(t => t.RequestId == entity.Id)
            .OrderByDescending(t => t.UpdatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (ticket is null)
        {
            ticket = new OfficeTicket
            {
                Code = await GenerateTicketCodeAsync(cancellationToken),
                RequestId = entity.Id,
                OfficeId = officeId,
                CitizenId = entity.UserId,
                Category = "هماهنگی تماس و امضای الکترونیکی",
                Subject = "اعلام رمز تأیید امضا",
                Description = body,
                Status = TicketStatus.Answered,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            ticket.Messages.Add(new TicketMessage
            {
                TicketId = ticket.Id,
                Author = TicketAuthor.Office,
                AuthorId = officeId,
                AuthorName = actorName ?? "دفتر قضایی",
                Body = body,
                CreatedAt = DateTime.UtcNow
            });
            db.OfficeTickets.Add(ticket);
        }
        else
        {
            ticket.Status = ticket.Status == TicketStatus.Closed ? TicketStatus.Answered : ticket.Status;
            ticket.UpdatedAt = DateTime.UtcNow;
            db.TicketMessages.Add(new TicketMessage
            {
                TicketId = ticket.Id,
                Author = TicketAuthor.Office,
                AuthorId = officeId,
                AuthorName = actorName ?? "دفتر قضایی",
                Body = body,
                CreatedAt = DateTime.UtcNow
            });
        }

        db.RequestEvents.Add(new RequestEvent
        {
            RequestId = entity.Id,
            Title = "تأیید امضای الکترونیکی",
            Description = eventDescription,
            Actor = actorName
        });

        await db.SaveChangesAsync(cancellationToken);
        await notifications.NotifyCitizenNewTicketAsync(ticket.Id, cancellationToken);

        var remaining = signatures.Where(s => !s.IsSigned).Select(s => s.SignerName).ToList();
        await notifications.NotifyCitizenRequestStatusAsync(
            entity.Id,
            Labels.Status(entity.Status),
            remaining.Count > 0
                ? $"امضاهای تأییدشده ثبت شد. در انتظار امضای: {string.Join("، ", remaining)}"
                : null,
            cancellationToken);
        return await LoadDetailAsync(id, cancellationToken);
    }

    /// <summary>
    /// ساخت فهرست امضاکنندگان بر اساس خواهان‌ها و وکیل/نماینده/قیم هر خواهان.
    /// اگر برای خواهان وکیل/نماینده/قیم تعیین شده باشد، همان شخص به‌جای خواهان امضا می‌کند.
    /// </summary>
    private async Task GenerateSignaturesAsync(Guid requestId, CancellationToken cancellationToken)
    {
        if (await db.RequestSignatures.AnyAsync(s => s.RequestId == requestId, cancellationToken))
        {
            return;
        }

        var request = await db.Requests
            .Include(r => r.Parties)
            .Include(r => r.Agents).ThenInclude(a => a.Plaintiffs)
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.Id == requestId, cancellationToken);
        if (request is null)
        {
            return;
        }

        var plaintiffs = request.Parties
            .Where(p => p.Role == RequestPartyRole.Plaintiff)
            .OrderBy(p => p.SortOrder)
            .ToList();

        var rows = new List<RequestSignature>();
        var agentGroups = new Dictionary<Guid, (RequestAgent Agent, List<string> Names)>();

        if (plaintiffs.Count == 0)
        {
            rows.Add(new RequestSignature
            {
                RequestId = request.Id,
                SignerName = FullName(request.User?.FirstName, request.User?.LastName, "درخواست‌دهنده"),
                SignerRole = nameof(RequestPartyRole.Plaintiff),
                SignerRoleLabel = "خواهان",
                SortOrder = 0
            });
        }
        else
        {
            var order = 0;
            foreach (var plaintiff in plaintiffs)
            {
                var agent = FindAgentForPlaintiff(request.Agents, plaintiff);
                if (agent is not null)
                {
                    if (!agentGroups.TryGetValue(agent.Id, out var group))
                    {
                        group = (agent, new List<string>());
                        agentGroups[agent.Id] = group;
                    }
                    group.Names.Add(PartyName(plaintiff));
                    continue;
                }

                rows.Add(new RequestSignature
                {
                    RequestId = request.Id,
                    PartyId = plaintiff.Id,
                    SignerName = PartyName(plaintiff),
                    SignerRole = nameof(RequestPartyRole.Plaintiff),
                    SignerRoleLabel = "خواهان",
                    SortOrder = order++
                });
            }

            foreach (var group in agentGroups.Values)
            {
                rows.Add(new RequestSignature
                {
                    RequestId = request.Id,
                    AgentId = group.Agent.Id,
                    SignerName = FullName(group.Agent.FirstName, group.Agent.LastName, AgentRoleLabel(group.Agent.Role)),
                    SignerRole = group.Agent.Role.ToString(),
                    SignerRoleLabel = AgentRoleLabel(group.Agent.Role),
                    RepresentedNames = string.Join("، ", group.Names),
                    SortOrder = order++
                });
            }
        }

        db.RequestSignatures.AddRange(rows);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static RequestAgent? FindAgentForPlaintiff(IEnumerable<RequestAgent> agents, RequestParty plaintiff)
    {
        var code = plaintiff.NationalCode;
        return agents
            .Where(a => a.ForAllPlaintiffs || (!string.IsNullOrWhiteSpace(code) && a.Plaintiffs.Any(p => p.NationalCode == code)))
            .OrderBy(a => a.Role == RequestAgentRole.Lawyer ? 0 : a.Role == RequestAgentRole.Representative ? 1 : 2)
            .ThenBy(a => a.SortOrder)
            .FirstOrDefault();
    }

    private static string PartyName(RequestParty party) =>
        party.Type == RequestPartyType.LegalIranian
            ? (string.IsNullOrWhiteSpace(party.CompanyName) ? "شخص حقوقی" : party.CompanyName!)
            : FullName(party.FirstName, party.LastName, "خواهان");

    private static string FullName(string? firstName, string? lastName, string fallback)
    {
        var name = $"{firstName} {lastName}".Trim();
        return string.IsNullOrWhiteSpace(name) ? fallback : name;
    }

    private static string AgentRoleLabel(RequestAgentRole role) => role switch
    {
        RequestAgentRole.Lawyer => "وکیل",
        RequestAgentRole.Representative => "نماینده",
        RequestAgentRole.Guardian => "قیم",
        _ => "وکیل"
    };

    public async Task<RequestDetailDto> ArchiveAsync(Guid id, bool isManager, Guid officeId, string? actorName, CancellationToken cancellationToken = default)
    {
        EnsureManager(isManager);

        var entity = await db.Requests.FirstOrDefaultAsync(r => r.Id == id && r.OfficeId == officeId, cancellationToken);
        if (entity is null)
        {
            throw AppErrors.NotFound();
        }

        entity.Status = RequestStatus.Archived;
        entity.UpdatedAt = DateTime.UtcNow;
        db.RequestEvents.Add(new RequestEvent
        {
            RequestId = entity.Id,
            Title = "آرشیو درخواست",
            Description = "درخواست به آرشیو دفتر قضایی منتقل شد.",
            Actor = actorName
        });

        await db.SaveChangesAsync(cancellationToken);
        await notifications.NotifyCitizenRequestStatusAsync(
            entity.Id,
            Labels.Status(RequestStatus.Archived),
            null,
            cancellationToken);
        return await LoadDetailAsync(id, cancellationToken);
    }

    public List<OptionDto> GetTicketCategories() =>
        Labels.TicketCategories.Select((value, index) => new OptionDto(index.ToString(), value)).ToList();

    public async Task<List<OfficeTicketSummaryDto>> GetTicketsAsync(
        bool isManager,
        Guid officeId,
        string? search = null,
        string? status = null,
        string? category = null,
        CancellationToken cancellationToken = default)
    {
        EnsureManager(isManager);

        var query = db.OfficeTickets
            .Where(t => t.OfficeId == officeId)
            .Include(t => t.Request)
            .Include(t => t.Citizen)
            .Include(t => t.Office)
            .Include(t => t.Messages)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<TicketStatus>(status, true, out var parsedStatus))
        {
            query = query.Where(t => t.Status == parsedStatus);
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            query = query.Where(t => t.Category == category);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(t =>
                t.Code.Contains(term) ||
                t.Subject.Contains(term) ||
                t.Request!.TrackingCode.Contains(term) ||
                (t.Citizen != null && (t.Citizen.FirstName.Contains(term) ||
                                       t.Citizen.LastName.Contains(term) ||
                                       t.Citizen.Mobile.Contains(term))));
        }

        var tickets = await query.OrderByDescending(t => t.UpdatedAt).ToListAsync(cancellationToken);
        return tickets.Select(t => t.ToSummary()).ToList();
    }

    public async Task<List<OfficeTicketSummaryDto>> GetTicketsByRequestAsync(Guid requestId, bool isManager, Guid officeId, CancellationToken cancellationToken = default)
    {
        EnsureManager(isManager);

        var tickets = await db.OfficeTickets
            .Where(t => t.RequestId == requestId && (t.OfficeId == officeId || t.OfficeId == Guid.Empty))
            .Include(t => t.Request)
            .Include(t => t.Citizen)
            .Include(t => t.Office)
            .Include(t => t.Messages)
            .OrderByDescending(t => t.UpdatedAt)
            .ToListAsync(cancellationToken);

        return tickets.Select(t => t.ToSummary()).ToList();
    }

    public async Task<OfficeTicketDetailDto> GetTicketAsync(Guid id, bool isManager, Guid officeId, CancellationToken cancellationToken = default)
    {
        EnsureManager(isManager);

        var ticket = await db.OfficeTickets
            .Where(t => t.Id == id && t.OfficeId == officeId)
            .Include(t => t.Request)
            .Include(t => t.Citizen)
            .Include(t => t.Office)
            .Include(t => t.Messages)
            .Include(t => t.Messages).ThenInclude(m => m.Attachments).ThenInclude(a => a.Attachment)
            .FirstOrDefaultAsync(cancellationToken);

        if (ticket is null)
        {
            throw AppErrors.NotFound();
        }

        return ticket.ToDetail();
    }

    public async Task<OfficeTicketDetailDto> CreateTicketAsync(CreateTicketDto request, bool isManager, Guid officeId, string? actorName, CancellationToken cancellationToken = default)
    {
        EnsureManager(isManager);

        if (string.IsNullOrWhiteSpace(request.Subject) || string.IsNullOrWhiteSpace(request.Description))
        {
            throw AppErrors.BadRequest("موضوع و توضیحات تیکت الزامی است.");
        }

        var linkedRequest = await db.Requests.FirstOrDefaultAsync(r => r.Id == request.RequestId, cancellationToken);
        if (linkedRequest is null)
        {
            throw AppErrors.NotFound();
        }

        if (linkedRequest.OfficeId is null)
        {
            linkedRequest.OfficeId = officeId;
            linkedRequest.AcceptedAt = DateTime.UtcNow;
            linkedRequest.DueAt = DateTime.UtcNow.AddHours(48);
            linkedRequest.Status = RequestStatus.AcceptedByOffice;
        }

        var category = Labels.TicketCategories.Contains(request.Category)
            ? request.Category
            : Labels.TicketCategories[0];

        var ticket = new OfficeTicket
        {
            Code = await GenerateTicketCodeAsync(cancellationToken),
            RequestId = linkedRequest.Id,
            OfficeId = officeId,
            CitizenId = linkedRequest.UserId,
            Category = category,
            Subject = request.Subject.Trim(),
            Description = request.Description.Trim(),
            Status = TicketStatus.Open,
            DueAt = DateTime.UtcNow.AddHours(48),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        ticket.Messages.Add(new TicketMessage
        {
            TicketId = ticket.Id,
            Author = TicketAuthor.Office,
            AuthorId = officeId,
            AuthorName = actorName ?? "دفتر قضایی",
            Body = request.Description.Trim(),
            CreatedAt = DateTime.UtcNow
        });
        db.OfficeTickets.Add(ticket);

        db.RequestEvents.Add(new RequestEvent
        {
            RequestId = linkedRequest.Id,
            Title = "ثبت تیکت پشتیبانی",
            Description = $"تیکت «{request.Subject.Trim()}» برای این درخواست ثبت شد.",
            Actor = actorName
        });

        await db.SaveChangesAsync(cancellationToken);
        await notifications.NotifyCitizenNewTicketAsync(ticket.Id, cancellationToken);

        return await LoadTicketAsync(ticket.Id, cancellationToken);
    }

    public async Task<OfficeTicketDetailDto> AddTicketMessageAsync(Guid id, TicketMessageInputDto request, bool isManager, Guid officeId, string? actorName, CancellationToken cancellationToken = default)
    {
        EnsureManager(isManager);

        if (string.IsNullOrWhiteSpace(request.Body))
        {
            throw AppErrors.BadRequest("متن پیام الزامی است.");
        }

        var ticket = await db.OfficeTickets.FirstOrDefaultAsync(t => t.Id == id && t.OfficeId == officeId, cancellationToken);
        if (ticket is null)
        {
            throw AppErrors.NotFound();
        }

        db.TicketMessages.Add(new TicketMessage
        {
            TicketId = ticket.Id,
            Author = TicketAuthor.Office,
            AuthorId = officeId,
            AuthorName = actorName ?? "دفتر قضایی",
            Body = request.Body.Trim(),
            CreatedAt = DateTime.UtcNow
        });

        if (ticket.Status == TicketStatus.Open || ticket.Status == TicketStatus.Answered)
        {
            ticket.Status = TicketStatus.InProgress;
        }

        ticket.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await notifications.NotifyCitizenTicketReplyAsync(ticket.Id, request.Body.Trim(), cancellationToken);

        return await LoadTicketAsync(id, cancellationToken);
    }

    public async Task<OfficeTicketDetailDto> StartTicketAsync(Guid id, bool isManager, Guid officeId, CancellationToken cancellationToken = default)
    {
        EnsureManager(isManager);

        var ticket = await db.OfficeTickets.FirstOrDefaultAsync(t => t.Id == id && t.OfficeId == officeId, cancellationToken);
        if (ticket is null)
        {
            throw AppErrors.NotFound();
        }

        ticket.Status = TicketStatus.InProgress;
        ticket.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        return await LoadTicketAsync(id, cancellationToken);
    }

    public async Task<OfficeTicketDetailDto> CloseTicketAsync(Guid id, CloseTicketDto request, bool isManager, Guid officeId, CancellationToken cancellationToken = default)
    {
        EnsureManager(isManager);

        var ticket = await db.OfficeTickets.FirstOrDefaultAsync(t => t.Id == id && t.OfficeId == officeId, cancellationToken);
        if (ticket is null)
        {
            throw AppErrors.NotFound();
        }

        ticket.Status = TicketStatus.Closed;
        ticket.CloseReason = request.Reason;
        ticket.ClosedAt = DateTime.UtcNow;
        ticket.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        return await LoadTicketAsync(id, cancellationToken);
    }

    public async Task<OfficeReportDto> GetReportAsync(bool isManager, Guid officeId, CancellationToken cancellationToken = default)
    {
        EnsureManager(isManager);

        var requests = await db.Requests
            .Where(r => r.OfficeId == officeId)
            .ToListAsync(cancellationToken);

        var accepted = requests.Where(r => r.AcceptedAt != null).ToList();
        var averageResponse = accepted.Count == 0
            ? 0
            : accepted.Average(r => Math.Max(0, (r.AcceptedAt!.Value - (r.SubmittedAt ?? r.CreatedAt)).TotalHours));

        var byKind = requests
            .GroupBy(r => r.Kind)
            .OrderByDescending(g => g.Count())
            .Select(g => new CountPointDto(Labels.Kind(g.Key), g.Count()))
            .ToList();

        var byStatus = requests
            .GroupBy(r => r.Status)
            .OrderByDescending(g => g.Count())
            .Select(g => new CountPointDto(Labels.Status(g.Key), g.Count()))
            .ToList();

        var monthNames = new[] { "فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور", "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند" };
        var calendar = new PersianCalendar();
        var monthly = requests
            .Where(r => r.CreatedAt >= DateTime.UtcNow.AddMonths(-6))
            .GroupBy(r => calendar.GetMonth(r.CreatedAt))
            .OrderBy(g => g.Key)
            .Select(g => new CountPointDto(monthNames[g.Key - 1], g.Count()))
            .ToList();

        return new OfficeReportDto(
            requests.Count,
            accepted.Count,
            requests.Count(r => r.Status == RequestStatus.Completed || r.Status == RequestStatus.Archived),
            requests.Count(r => r.Status == RequestStatus.NeedsRevision),
            Math.Round(averageResponse, 1),
            byKind,
            byStatus,
            monthly);
    }

    public async Task<OfficePerformanceDto> GetPerformanceAsync(bool isManager, Guid officeId, CancellationToken cancellationToken = default)
    {
        EnsureManager(isManager);

        var requests = await db.Requests.Where(r => r.OfficeId == officeId).ToListAsync(cancellationToken);
        var completed = requests.Count(r => r.Status == RequestStatus.Completed || r.Status == RequestStatus.Archived);
        var revision = requests.Count(r => r.Status == RequestStatus.NeedsRevision);
        var accepted = requests.Count(r => r.AcceptedAt != null);
        var acceptRate = requests.Count == 0 ? 0 : (int)Math.Round(accepted * 100.0 / requests.Count);
        var completionRate = requests.Count == 0 ? 0 : (int)Math.Round(completed * 100.0 / requests.Count);

        var metrics = new List<PerformanceMetricDto>
        {
            new("نرخ پذیرش درخواست", $"{acceptRate}%", "نسبت درخواست‌های پذیرفته‌شده به کل", acceptRate),
            new("نرخ تکمیل پرونده", $"{completionRate}%", $"{completed} پرونده تکمیل‌شده", completionRate),
            new("درخواست‌های نیازمند اصلاح", revision.ToString(), "موارد بازگشتی برای اصلاح", Math.Max(4, 100 - revision * 8)),
            new("رضایت مراجعان", "۴٫۶ از ۵", "میانگین امتیاز بازخورد", 92)
        };

        var weekly = Enumerable.Range(0, 7)
            .Select(offset => DateTime.UtcNow.Date.AddDays(-6 + offset))
            .Select(day => new CountPointDto(
                day.ToString("ddd", new CultureInfo("fa-IR")),
                requests.Count(r => r.UpdatedAt.Date == day)))
            .ToList();

        return new OfficePerformanceDto(21.7, 11, "برنزی", metrics, weekly);
    }

    public async Task<OfficeAccountDto> GetAccountAsync(bool isManager, Guid officeId, CancellationToken cancellationToken = default)
    {
        EnsureManager(isManager);

        var user = await db.Users
            .Include(u => u.Province)
            .Include(u => u.City)
            .FirstOrDefaultAsync(u => u.Id == officeId, cancellationToken);

        if (user is null)
        {
            throw AppErrors.NotFound();
        }

        return new OfficeAccountDto(
            "دفتر قضایی مرکزی",
            OfficeCode,
            $"{user.FirstName} {user.LastName}".Trim(),
            user.Mobile,
            user.NationalCode,
            user.Province?.Name,
            user.City?.Name,
            user.Address,
            user.CreatedAt.ToString("O"),
            "۰۲۱-۵۸۹۸۳۲۰۰",
            "office4448@adliran.ir");
    }

    private static void EnsureManager(bool isManager)
    {
        if (!isManager)
        {
            throw AppErrors.Forbidden();
        }
    }

    private async Task<RequestDetailDto> LoadDetailAsync(Guid id, CancellationToken cancellationToken)
    {
        var detail = await db.LoadDetailAsync(id, cancellationToken);
        return detail!.ToDetail();
    }

    private async Task<OfficeTicketDetailDto> LoadTicketAsync(Guid id, CancellationToken cancellationToken)
    {
        var ticket = await db.OfficeTickets
            .Include(t => t.Request)
            .Include(t => t.Citizen)
            .Include(t => t.Office)
            .Include(t => t.Messages)
            .FirstAsync(t => t.Id == id, cancellationToken);

        return ticket.ToDetail();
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
}
