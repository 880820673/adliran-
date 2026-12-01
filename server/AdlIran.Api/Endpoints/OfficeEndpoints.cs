using System.Globalization;
using AdlIran.Api.Contracts;
using AdlIran.Api.Data;
using AdlIran.Api.Domain;
using AdlIran.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AdlIran.Api.Endpoints;

public static class OfficeEndpoints
{
    private const string OfficeCode = "4448";

    public static void MapOfficeEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/office").RequireAuthorization().WithTags("Office");

        group.MapGet("/summary", async (HttpContext context, AppDbContext db) =>
        {
            if (!context.User.IsManager())
            {
                return Results.Forbid();
            }

            var officeId = context.User.GetUserId();
            var now = DateTime.UtcNow;

            var poolCount = await db.Requests.CountAsync(r =>
                r.Status == RequestStatus.AwaitingOffice && r.OfficeId == null);

            var mine = await db.Requests
                .Where(r => r.OfficeId == officeId &&
                            r.Status != RequestStatus.Completed &&
                            r.Status != RequestStatus.Archived)
                .Select(r => new { r.Status, r.DueAt })
                .ToListAsync();

            var completedCount = await db.Requests.CountAsync(r =>
                r.OfficeId == officeId &&
                (r.Status == RequestStatus.Completed || r.Status == RequestStatus.Archived));

            var tickets = await db.OfficeTickets
                .Where(t => t.OfficeId == officeId)
                .Select(t => new { t.Status })
                .ToListAsync();

            var ticketsCount = tickets.Count(t => t.Status != TicketStatus.Closed);
            var incoming = tickets.Count(t => t.Status == TicketStatus.Answered);
            var dueSoon = mine.Count(r => r.DueAt != null && r.DueAt <= now.AddHours(8));

            var result = new OfficeSummaryDto(
                "دفتر قضایی مرکزی",
                OfficeCode,
                poolCount,
                mine.Count,
                completedCount,
                ticketsCount,
                incoming,
                dueSoon,
                21.7,
                11,
                "برنزی",
                dueSoon > 0 ? $"{dueSoon} مرحله در خطر دیر شدن" : "عملکرد مطلوب");

            return Results.Ok(result);
        });

        group.MapGet("/requests", async (HttpContext context, AppDbContext db, string scope = "mine", string? search = null,
            string? kind = null, string? status = null, string assignee = "me") =>
        {
            if (!context.User.IsManager())
            {
                return Results.Forbid();
            }

            var officeId = context.User.GetUserId();
            var query = db.Requests
                .Include(r => r.User)
                .Include(r => r.Office)
                .Include(r => r.RequestContacts).ThenInclude(rc => rc.Contact)
                .Include(r => r.Attachments).ThenInclude(a => a.Attachment)
                .Include(r => r.Tickets)
                .AsQueryable();

            query = scope switch
            {
                "pool" => query.Where(r => r.Status == RequestStatus.AwaitingOffice && r.OfficeId == null),
                "completed" => query.Where(r => r.OfficeId == officeId &&
                                                (r.Status == RequestStatus.Completed || r.Status == RequestStatus.Archived)),
                "all" => query.Where(r => r.OfficeId == officeId || r.OfficeId == null),
                _ => assignee == "none"
                    ? query.Where(r => r.OfficeId == null && r.Status == RequestStatus.AwaitingOffice)
                    : assignee == "all"
                        ? query.Where(r => r.OfficeId == officeId || r.OfficeId == null)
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
                .ToListAsync();

            return Results.Ok(requests.Select(r => r.ToSummary()));
        });

        group.MapGet("/requests/{id:guid}", async (Guid id, HttpContext context, AppDbContext db) =>
        {
            if (!context.User.IsManager())
            {
                return Results.Forbid();
            }

            var entity = await RequestEndpoints.LoadDetail(db, id);
            return entity is null ? Results.NotFound() : Results.Ok(entity.ToDetail());
        });

        group.MapPost("/requests/{id:guid}/claim", async (Guid id, HttpContext context, AppDbContext db) =>
        {
            if (!context.User.IsManager())
            {
                return Results.Forbid();
            }

            var officeId = context.User.GetUserId();
            var entity = await db.Requests.FirstOrDefaultAsync(r => r.Id == id);
            if (entity is null)
            {
                return Results.NotFound();
            }

            if (entity.OfficeId != null)
            {
                return Results.BadRequest(new { message = "این درخواست قبلاً توسط دفتر دیگری پذیرفته شده است." });
            }

            if (entity.Status != RequestStatus.AwaitingOffice)
            {
                return Results.BadRequest(new { message = "این درخواست در استخر درخواست‌های باز نیست." });
            }

            entity.OfficeId = officeId;
            entity.Status = RequestStatus.AcceptedByOffice;
            entity.AcceptedAt = DateTime.UtcNow;
            entity.DueAt = DateTime.UtcNow.AddHours(48);
            entity.CurrentStep = 2;
            entity.UpdatedAt = DateTime.UtcNow;
            db.RequestEvents.Add(new RequestEvent
            {
                RequestId = entity.Id,
                Title = "پذیرش درخواست توسط دفتر",
                Description = "درخواست از استخر درخواست‌های باز برداشته و به کارتابل دفتر منتقل شد.",
                Actor = context.User.Identity?.Name
            });

            await db.SaveChangesAsync();
            var detail = await RequestEndpoints.LoadDetail(db, id);
            return Results.Ok(detail!.ToDetail());
        });

        group.MapPost("/requests/{id:guid}/revision", async (Guid id, RevisionDto request, HttpContext context, AppDbContext db) =>
        {
            if (!context.User.IsManager())
            {
                return Results.Forbid();
            }

            if (string.IsNullOrWhiteSpace(request.Note))
            {
                return Results.BadRequest(new { message = "توضیح موارد نیازمند اصلاح الزامی است." });
            }

            var officeId = context.User.GetUserId();
            var entity = await db.Requests.FirstOrDefaultAsync(r => r.Id == id && r.OfficeId == officeId);
            if (entity is null)
            {
                return Results.NotFound();
            }

            entity.Status = RequestStatus.NeedsRevision;
            entity.RevisionNote = request.Note.Trim();
            entity.ReviewNote = request.Note.Trim();
            entity.CurrentStep = 2;
            entity.DueAt = DateTime.UtcNow.AddHours(48);
            entity.UpdatedAt = DateTime.UtcNow;
            db.RequestEvents.Add(new RequestEvent
            {
                RequestId = entity.Id,
                Title = "اعلام نیازمند اصلاح",
                Description = request.Note.Trim(),
                Actor = context.User.Identity?.Name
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
                Code = await GenerateTicketCode(db),
                DueAt = DateTime.UtcNow.AddHours(48),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            ticket.Messages.Add(new TicketMessage
            {
                TicketId = ticket.Id,
                Author = TicketAuthor.Office,
                AuthorId = officeId,
                AuthorName = context.User.Identity?.Name ?? "دفتر قضایی",
                Body = request.Note.Trim(),
                CreatedAt = DateTime.UtcNow
            });
            db.OfficeTickets.Add(ticket);

            await db.SaveChangesAsync();
            var detail = await RequestEndpoints.LoadDetail(db, id);
            return Results.Ok(detail!.ToDetail());
        });

        group.MapPost("/requests/{id:guid}/reject", async (Guid id, RejectDto request, HttpContext context, AppDbContext db) =>
        {
            if (!context.User.IsManager())
            {
                return Results.Forbid();
            }

            var officeId = context.User.GetUserId();
            var entity = await db.Requests.FirstOrDefaultAsync(r => r.Id == id && r.OfficeId == officeId);
            if (entity is null)
            {
                return Results.NotFound();
            }

            entity.Status = RequestStatus.Rejected;
            entity.ReviewNote = request.Note;
            entity.UpdatedAt = DateTime.UtcNow;
            db.RequestEvents.Add(new RequestEvent
            {
                RequestId = entity.Id,
                Title = "رد درخواست در دفتر قضایی",
                Description = string.IsNullOrWhiteSpace(request.Note) ? "درخواست توسط دفتر رد شد." : request.Note.Trim(),
                Actor = context.User.Identity?.Name
            });

            await db.SaveChangesAsync();
            var detail = await RequestEndpoints.LoadDetail(db, id);
            return Results.Ok(detail!.ToDetail());
        });

        group.MapPost("/requests/{id:guid}/confirm-payment", async (Guid id, HttpContext context, AppDbContext db) =>
        {
            if (!context.User.IsManager())
            {
                return Results.Forbid();
            }

            var officeId = context.User.GetUserId();
            var entity = await db.Requests.FirstOrDefaultAsync(r => r.Id == id && r.OfficeId == officeId);
            if (entity is null)
            {
                return Results.NotFound();
            }

            if (!entity.IsPaid)
            {
                return Results.BadRequest(new { message = "پرداختی برای این درخواست ثبت نشده است." });
            }

            entity.Status = RequestStatus.PaymentConfirmed;
            entity.UpdatedAt = DateTime.UtcNow;
            db.RequestEvents.Add(new RequestEvent
            {
                RequestId = entity.Id,
                Title = "تأیید پرداخت",
                Description = "پرداخت هزینه خدمات توسط دفتر تأیید شد.",
                Actor = context.User.Identity?.Name
            });

            await db.SaveChangesAsync();
            var detail = await RequestEndpoints.LoadDetail(db, id);
            return Results.Ok(detail!.ToDetail());
        });

        group.MapPost("/requests/{id:guid}/archive", async (Guid id, HttpContext context, AppDbContext db) =>
        {
            if (!context.User.IsManager())
            {
                return Results.Forbid();
            }

            var officeId = context.User.GetUserId();
            var entity = await db.Requests.FirstOrDefaultAsync(r => r.Id == id && r.OfficeId == officeId);
            if (entity is null)
            {
                return Results.NotFound();
            }

            entity.Status = RequestStatus.Archived;
            entity.UpdatedAt = DateTime.UtcNow;
            db.RequestEvents.Add(new RequestEvent
            {
                RequestId = entity.Id,
                Title = "آرشیو درخواست",
                Description = "درخواست به آرشیو دفتر قضایی منتقل شد.",
                Actor = context.User.Identity?.Name
            });

            await db.SaveChangesAsync();
            var detail = await RequestEndpoints.LoadDetail(db, id);
            return Results.Ok(detail!.ToDetail());
        });

        group.MapGet("/tickets/categories", () => Results.Ok(Labels.TicketCategories.Select((value, index) => new OptionDto(index.ToString(), value))));

        group.MapGet("/tickets", async (HttpContext context, AppDbContext db, string? search = null, string? status = null,
            string? category = null) =>
        {
            if (!context.User.IsManager())
            {
                return Results.Forbid();
            }

            var officeId = context.User.GetUserId();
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

            var tickets = await query.OrderByDescending(t => t.UpdatedAt).ToListAsync();
            return Results.Ok(tickets.Select(t => t.ToSummary()));
        });

        group.MapGet("/tickets/by-request/{requestId:guid}", async (Guid requestId, HttpContext context, AppDbContext db) =>
        {
            if (!context.User.IsManager())
            {
                return Results.Forbid();
            }

            var officeId = context.User.GetUserId();
            var tickets = await db.OfficeTickets
                .Where(t => t.RequestId == requestId && (t.OfficeId == officeId || t.OfficeId == Guid.Empty))
                .Include(t => t.Request)
                .Include(t => t.Citizen)
                .Include(t => t.Office)
                .Include(t => t.Messages)
                .OrderByDescending(t => t.UpdatedAt)
                .ToListAsync();

            return Results.Ok(tickets.Select(t => t.ToSummary()));
        });

        group.MapGet("/tickets/{id:guid}", async (Guid id, HttpContext context, AppDbContext db) =>
        {
            if (!context.User.IsManager())
            {
                return Results.Forbid();
            }

            var officeId = context.User.GetUserId();
            var ticket = await db.OfficeTickets
                .Where(t => t.Id == id && t.OfficeId == officeId)
                .Include(t => t.Request)
                .Include(t => t.Citizen)
                .Include(t => t.Office)
                .Include(t => t.Messages)
                .FirstOrDefaultAsync();

            return ticket is null ? Results.NotFound() : Results.Ok(ticket.ToDetail());
        });

        group.MapPost("/tickets", async (CreateTicketDto request, HttpContext context, AppDbContext db) =>
        {
            if (!context.User.IsManager())
            {
                return Results.Forbid();
            }

            if (string.IsNullOrWhiteSpace(request.Subject) || string.IsNullOrWhiteSpace(request.Description))
            {
                return Results.BadRequest(new { message = "موضوع و توضیحات تیکت الزامی است." });
            }

            var officeId = context.User.GetUserId();
            var linkedRequest = await db.Requests.FirstOrDefaultAsync(r => r.Id == request.RequestId);
            if (linkedRequest is null)
            {
                return Results.NotFound();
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
                Code = await GenerateTicketCode(db),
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
                AuthorName = context.User.Identity?.Name ?? "دفتر قضایی",
                Body = request.Description.Trim(),
                CreatedAt = DateTime.UtcNow
            });
            db.OfficeTickets.Add(ticket);

            db.RequestEvents.Add(new RequestEvent
            {
                RequestId = linkedRequest.Id,
                Title = "ثبت تیکت پشتیبانی",
                Description = $"تیکت «{request.Subject.Trim()}» برای این درخواست ثبت شد.",
                Actor = context.User.Identity?.Name
            });

            await db.SaveChangesAsync();

            var detail = await db.OfficeTickets
                .Include(t => t.Request)
                .Include(t => t.Citizen)
                .Include(t => t.Office)
                .Include(t => t.Messages)
                .FirstAsync(t => t.Id == ticket.Id);

            return Results.Ok(detail.ToDetail());
        });

        group.MapPost("/tickets/{id:guid}/messages", async (Guid id, TicketMessageInputDto request, HttpContext context, AppDbContext db) =>
        {
            if (!context.User.IsManager())
            {
                return Results.Forbid();
            }

            if (string.IsNullOrWhiteSpace(request.Body))
            {
                return Results.BadRequest(new { message = "متن پیام الزامی است." });
            }

            var officeId = context.User.GetUserId();
            var ticket = await db.OfficeTickets.FirstOrDefaultAsync(t => t.Id == id && t.OfficeId == officeId);
            if (ticket is null)
            {
                return Results.NotFound();
            }

            db.TicketMessages.Add(new TicketMessage
            {
                TicketId = ticket.Id,
                Author = TicketAuthor.Office,
                AuthorId = officeId,
                AuthorName = context.User.Identity?.Name ?? "دفتر قضایی",
                Body = request.Body.Trim(),
                CreatedAt = DateTime.UtcNow
            });

            if (ticket.Status == TicketStatus.Open || ticket.Status == TicketStatus.Answered)
            {
                ticket.Status = TicketStatus.InProgress;
            }

            ticket.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();

            var detail = await db.OfficeTickets
                .Include(t => t.Request)
                .Include(t => t.Citizen)
                .Include(t => t.Office)
                .Include(t => t.Messages)
                .FirstAsync(t => t.Id == id);

            return Results.Ok(detail.ToDetail());
        });

        group.MapPost("/tickets/{id:guid}/start", async (Guid id, HttpContext context, AppDbContext db) =>
        {
            if (!context.User.IsManager())
            {
                return Results.Forbid();
            }

            var officeId = context.User.GetUserId();
            var ticket = await db.OfficeTickets.FirstOrDefaultAsync(t => t.Id == id && t.OfficeId == officeId);
            if (ticket is null)
            {
                return Results.NotFound();
            }

            ticket.Status = TicketStatus.InProgress;
            ticket.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
            return Results.Ok(await LoadTicket(db, id));
        });

        group.MapPost("/tickets/{id:guid}/close", async (Guid id, CloseTicketDto request, HttpContext context, AppDbContext db) =>
        {
            if (!context.User.IsManager())
            {
                return Results.Forbid();
            }

            var officeId = context.User.GetUserId();
            var ticket = await db.OfficeTickets.FirstOrDefaultAsync(t => t.Id == id && t.OfficeId == officeId);
            if (ticket is null)
            {
                return Results.NotFound();
            }

            ticket.Status = TicketStatus.Closed;
            ticket.CloseReason = request.Reason;
            ticket.ClosedAt = DateTime.UtcNow;
            ticket.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();

            return Results.Ok(await LoadTicket(db, id));
        });

        group.MapGet("/reports", async (HttpContext context, AppDbContext db) =>
        {
            if (!context.User.IsManager())
            {
                return Results.Forbid();
            }

            var officeId = context.User.GetUserId();
            var requests = await db.Requests
                .Where(r => r.OfficeId == officeId)
                .ToListAsync();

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

            var report = new OfficeReportDto(
                requests.Count,
                accepted.Count,
                requests.Count(r => r.Status == RequestStatus.Completed || r.Status == RequestStatus.Archived),
                requests.Count(r => r.Status == RequestStatus.NeedsRevision),
                Math.Round(averageResponse, 1),
                byKind,
                byStatus,
                monthly);

            return Results.Ok(report);
        });

        group.MapGet("/performance", async (HttpContext context, AppDbContext db) =>
        {
            if (!context.User.IsManager())
            {
                return Results.Forbid();
            }

            var officeId = context.User.GetUserId();
            var requests = await db.Requests.Where(r => r.OfficeId == officeId).ToListAsync();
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

            var performance = new OfficePerformanceDto(21.7, 11, "برنزی", metrics, weekly);
            return Results.Ok(performance);
        });

        group.MapGet("/account", async (HttpContext context, AppDbContext db) =>
        {
            if (!context.User.IsManager())
            {
                return Results.Forbid();
            }

            var user = await db.Users
                .Include(u => u.Province)
                .Include(u => u.City)
                .FirstOrDefaultAsync(u => u.Id == context.User.GetUserId());

            if (user is null)
            {
                return Results.NotFound();
            }

            var account = new OfficeAccountDto(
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
                "office4448@adafzar.ir");

            return Results.Ok(account);
        });
    }

    private static async Task<OfficeTicketDetailDto> LoadTicket(AppDbContext db, Guid id)
    {
        var ticket = await db.OfficeTickets
            .Include(t => t.Request)
            .Include(t => t.Citizen)
            .Include(t => t.Office)
            .Include(t => t.Messages)
            .FirstAsync(t => t.Id == id);
        return ticket.ToDetail();
    }

    private static async Task<string> GenerateTicketCode(AppDbContext db)
    {
        var random = new Random();
        for (var i = 0; i < 20; i++)
        {
            var code = $"TK-1405-{random.Next(10000, 99999)}";
            if (!await db.OfficeTickets.AnyAsync(t => t.Code == code))
            {
                return code;
            }
        }

        return $"TK-1405-{DateTime.UtcNow.Ticks % 100000}";
    }
}
