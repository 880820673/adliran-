using System.Globalization;
using System.Text.RegularExpressions;
using AdlIran.Application.Abstractions;
using AdlIran.Application.Common;
using AdlIran.Application.Contracts;
using AdlIran.Domain;
using Microsoft.EntityFrameworkCore;

namespace AdlIran.Application.Services;

public class AdminService(
    IApplicationDbContext db,
    IPasswordHasher passwordHasher,
    BaleNotificationService notifications)
{
    private static readonly Regex MobileRegex = new("^09\\d{9}$", RegexOptions.Compiled);
    private static readonly Regex OfficeCodeRegex = new("^\\d{4}$", RegexOptions.Compiled);

    private static readonly string[] MonthNames =
    {
        "فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور",
        "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند"
    };

    public async Task<AdminDashboardDto> GetDashboardAsync(CancellationToken cancellationToken = default)
    {
        var totalUsers = await db.Users.CountAsync(cancellationToken);
        var citizens = await db.Users.CountAsync(u => u.Role == UserRole.Citizen, cancellationToken);
        var offices = await db.Users.CountAsync(u => u.Role == UserRole.OfficeManager, cancellationToken);
        var admins = await db.Users.CountAsync(u => u.Role == UserRole.Admin, cancellationToken);

        var totalRequests = await db.Requests.CountAsync(cancellationToken);
        var openRequests = await db.Requests.CountAsync(r =>
            r.Status != RequestStatus.Completed &&
            r.Status != RequestStatus.Rejected &&
            r.Status != RequestStatus.Archived, cancellationToken);
        var completedRequests = await db.Requests.CountAsync(r => r.Status == RequestStatus.Completed, cancellationToken);
        var rejectedRequests = await db.Requests.CountAsync(r => r.Status == RequestStatus.Rejected, cancellationToken);

        var paidRevenue = await db.Requests
            .Where(r => r.IsPaid)
            .SumAsync(r => (long?)r.Amount, cancellationToken) ?? 0;
        var pendingRevenue = await db.Requests
            .Where(r => !r.IsPaid)
            .SumAsync(r => (long?)r.Amount, cancellationToken) ?? 0;

        var openTickets = await db.OfficeTickets.CountAsync(t => t.Status != TicketStatus.Closed, cancellationToken);
        var totalContacts = await db.Contacts.CountAsync(cancellationToken);

        var statusCounts = await db.Requests
            .AsNoTracking()
            .GroupBy(r => r.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);

        var statusBreakdown = statusCounts
            .OrderBy(item => item.Status)
            .Select(item => new CountPointDto(Labels.Status(item.Status), item.Count))
            .ToList();

        var since = DateTime.UtcNow.AddMonths(-5);
        var recentDates = await db.Requests
            .AsNoTracking()
            .Where(r => r.CreatedAt >= since)
            .Select(r => r.CreatedAt)
            .ToListAsync(cancellationToken);

        var calendar = new PersianCalendar();
        var monthly = Enumerable.Range(0, 6)
            .Select(offset => DateTime.UtcNow.AddMonths(-5 + offset))
            .Select(month => new CountPointDto(
                MonthNames[calendar.GetMonth(month) - 1],
                recentDates.Count(date =>
                    calendar.GetYear(date) == calendar.GetYear(month) &&
                    calendar.GetMonth(date) == calendar.GetMonth(month))))
            .ToList();

        var recentRequests = (await db.WithSummaryDetails()
                .AsNoTracking()
                .AsSplitQuery()
                .OrderByDescending(r => r.UpdatedAt)
                .Take(6)
                .ToListAsync(cancellationToken))
            .Select(r => r.ToSummary())
            .ToList();

        var recentAudit = await db.AuditLogs
            .AsNoTracking()
            .OrderByDescending(log => log.CreatedAt)
            .Take(6)
            .Select(log => new AuditLogDto(
                log.Id,
                log.ActorId,
                log.ActorName,
                log.Action,
                log.EntityType,
                log.EntityId,
                log.Details,
                log.CreatedAt))
            .ToListAsync(cancellationToken);

        var aiSummary = await BuildAiUsageSummaryAsync(cancellationToken);

        return new AdminDashboardDto(
            totalUsers,
            citizens,
            offices,
            admins,
            totalRequests,
            openRequests,
            completedRequests,
            rejectedRequests,
            paidRevenue,
            pendingRevenue,
            openTickets,
            totalContacts,
            statusBreakdown,
            monthly,
            recentRequests,
            recentAudit,
            aiSummary);
    }

    public async Task<AdminAiUsageDto> GetAiUsageAsync(
        int? year,
        int? month,
        CancellationToken cancellationToken = default)
    {
        var calendar = new PersianCalendar();
        var nowIran = DateTime.UtcNow.AddHours(3.5);
        var resolvedYear = year is >= 1300 and <= 1500 ? year.Value : calendar.GetYear(nowIran);
        var resolvedMonth = month is >= 1 and <= 12 ? month.Value : calendar.GetMonth(nowIran);
        var (startUtc, endUtc) = ResolvePersianMonthRange(resolvedYear, resolvedMonth);

        var logs = await db.AiUsageLogs
            .AsNoTracking()
            .Where(log => log.CreatedAt >= startUtc && log.CreatedAt < endUtc)
            .ToListAsync(cancellationToken);

        var userIds = logs
            .Where(log => log.UserId is not null)
            .Select(log => log.UserId!.Value)
            .Distinct()
            .ToList();

        var users = userIds.Count == 0
            ? new Dictionary<Guid, (string Name, string Mobile)>()
            : (await db.Users
                .AsNoTracking()
                .Where(user => userIds.Contains(user.Id))
                .Select(user => new { user.Id, user.FirstName, user.LastName, user.Mobile })
                .ToListAsync(cancellationToken))
                .ToDictionary(
                    user => user.Id,
                    user =>
                    {
                        var name = string.Join(" ", new[] { user.FirstName, user.LastName }
                            .Where(part => !string.IsNullOrWhiteSpace(part)));
                        return (name.Length > 0 ? name : user.Mobile ?? "کاربر", user.Mobile ?? string.Empty);
                    });

        var totalPrompt = logs.Sum(log => log.PromptTokens);
        var totalCompletion = logs.Sum(log => log.CompletionTokens);
        var totalTokens = logs.Sum(log => log.TotalTokens);

        var byOperation = logs
            .GroupBy(log => string.IsNullOrWhiteSpace(log.Operation) ? "Other" : log.Operation)
            .OrderByDescending(group => group.Sum(log => log.TotalTokens))
            .Select(group => new AiUsageBreakdownDto(
                group.Key,
                OperationLabel(group.Key),
                group.Count(),
                group.Sum(log => log.PromptTokens),
                group.Sum(log => log.CompletionTokens),
                group.Sum(log => log.TotalTokens)))
            .ToList();

        var byModel = logs
            .GroupBy(log => string.IsNullOrWhiteSpace(log.Model) ? "نامشخص" : log.Model!)
            .OrderByDescending(group => group.Sum(log => log.TotalTokens))
            .Select(group => new AiUsageBreakdownDto(
                group.Key,
                group.Key,
                group.Count(),
                group.Sum(log => log.PromptTokens),
                group.Sum(log => log.CompletionTokens),
                group.Sum(log => log.TotalTokens)))
            .ToList();

        var daysInMonth = calendar.GetDaysInMonth(resolvedYear, resolvedMonth);
        var daily = Enumerable.Range(1, daysInMonth)
            .Select(day =>
            {
                var dayLogs = logs
                    .Where(log => calendar.GetDayOfMonth(log.CreatedAt.AddHours(3.5)) == day)
                    .ToList();
                return new AiUsageDailyDto(
                    day.ToString(CultureInfo.InvariantCulture),
                    PersianDigits(day.ToString(CultureInfo.InvariantCulture)),
                    dayLogs.Count,
                    dayLogs.Sum(log => log.PromptTokens),
                    dayLogs.Sum(log => log.CompletionTokens),
                    dayLogs.Sum(log => log.TotalTokens));
            })
            .ToList();

        var topUsers = logs
            .GroupBy(log => log.UserId)
            .Select(group =>
            {
                string name;
                string? mobile = null;
                if (group.Key is Guid userId && users.TryGetValue(userId, out var user))
                {
                    name = user.Item1;
                    mobile = string.IsNullOrWhiteSpace(user.Item2) ? null : user.Item2;
                }
                else
                {
                    name = "کاربر نامشخص";
                }

                return new AiUsageUserDto(
                    group.Key,
                    name,
                    mobile,
                    group.Count(),
                    group.Sum(log => log.TotalTokens));
            })
            .OrderByDescending(item => item.TotalTokens)
            .Take(10)
            .ToList();

        var recent = logs
            .OrderByDescending(log => log.CreatedAt)
            .Take(25)
            .Select(log =>
            {
                string? userName = null;
                if (log.UserId is Guid userId && users.TryGetValue(userId, out var user))
                {
                    userName = user.Item1;
                }

                return new AiUsageRecordDto(
                    log.Id,
                    log.Operation,
                    OperationLabel(log.Operation),
                    log.Model,
                    log.PromptTokens,
                    log.CompletionTokens,
                    log.TotalTokens,
                    log.CreatedAt,
                    userName,
                    log.SessionId);
            })
            .ToList();

        return new AdminAiUsageDto(
            resolvedYear,
            resolvedMonth,
            $"{MonthNames[resolvedMonth - 1]} {PersianDigits(resolvedYear.ToString(CultureInfo.InvariantCulture))}",
            logs.Count,
            totalPrompt,
            totalCompletion,
            totalTokens,
            byOperation,
            byModel,
            daily,
            topUsers,
            recent);
    }

    private async Task<AdminAiUsageSummaryDto> BuildAiUsageSummaryAsync(CancellationToken cancellationToken)
    {
        var calendar = new PersianCalendar();
        var nowIran = DateTime.UtcNow.AddHours(3.5);
        var year = calendar.GetYear(nowIran);
        var month = calendar.GetMonth(nowIran);
        var (startUtc, endUtc) = ResolvePersianMonthRange(year, month);

        var logs = await db.AiUsageLogs
            .AsNoTracking()
            .Where(log => log.CreatedAt >= startUtc && log.CreatedAt < endUtc)
            .Select(log => new { log.Operation, log.PromptTokens, log.CompletionTokens, log.TotalTokens })
            .ToListAsync(cancellationToken);

        var byOperation = logs
            .GroupBy(log => string.IsNullOrWhiteSpace(log.Operation) ? "Other" : log.Operation)
            .OrderByDescending(group => group.Sum(log => log.TotalTokens))
            .Select(group => new AiUsageBreakdownDto(
                group.Key,
                OperationLabel(group.Key),
                group.Count(),
                group.Sum(log => log.PromptTokens),
                group.Sum(log => log.CompletionTokens),
                group.Sum(log => log.TotalTokens)))
            .ToList();

        return new AdminAiUsageSummaryDto(
            year,
            month,
            $"{MonthNames[month - 1]} {PersianDigits(year.ToString(CultureInfo.InvariantCulture))}",
            logs.Count,
            logs.Sum(log => log.PromptTokens),
            logs.Sum(log => log.CompletionTokens),
            logs.Sum(log => log.TotalTokens),
            byOperation);
    }

    private static (DateTime StartUtc, DateTime EndUtc) ResolvePersianMonthRange(int year, int month)
    {
        var calendar = new PersianCalendar();
        var startLocal = calendar.ToDateTime(year, month, 1, 0, 0, 0, 0);
        var nextLocal = month == 12
            ? calendar.ToDateTime(year + 1, 1, 1, 0, 0, 0, 0)
            : calendar.ToDateTime(year, month + 1, 1, 0, 0, 0, 0);

        var startUtc = DateTime.SpecifyKind(startLocal.AddHours(-3.5), DateTimeKind.Utc);
        var endUtc = DateTime.SpecifyKind(nextLocal.AddHours(-3.5), DateTimeKind.Utc);
        return (startUtc, endUtc);
    }

    private static string OperationLabel(string operation) => operation switch
    {
        "Chat" => "گفتگوی مشاور",
        "Analysis" => "تحلیل و ساخت پیش‌نویس",
        "AdvisorChat" => "پرسش عمومی از مشاور",
        _ => operation
    };

    private static string PersianDigits(string value) =>
        string.Concat(value.Select(character =>
            character is >= '0' and <= '9' ? (char)('۰' + (character - '0')) : character));

    public async Task<AdminBadgeDto> GetBadgesAsync(CancellationToken cancellationToken = default)
    {
        var openRequests = await db.Requests.CountAsync(r =>
            r.Status != RequestStatus.Completed &&
            r.Status != RequestStatus.Rejected &&
            r.Status != RequestStatus.Archived, cancellationToken);
        var openTickets = await db.OfficeTickets.CountAsync(t => t.Status != TicketStatus.Closed, cancellationToken);
        var offices = await db.Users.CountAsync(u => u.Role == UserRole.OfficeManager, cancellationToken);
        var users = await db.Users.CountAsync(cancellationToken);

        return new AdminBadgeDto(openRequests, openTickets, offices, users);
    }

    public async Task<PagedResultDto<AdminUserDto>> GetUsersAsync(
        string? search,
        string? role,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var paging = NormalizePaging(page, pageSize);
        var query = db.Users.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(role) && Enum.TryParse<UserRole>(role, true, out var parsedRole))
        {
            query = query.Where(u => u.Role == parsedRole);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(u =>
                u.Mobile.Contains(term) ||
                u.FirstName.Contains(term) ||
                u.LastName.Contains(term) ||
                (u.NationalCode != null && u.NationalCode.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var users = await query
            .OrderByDescending(u => u.CreatedAt)
            .Skip(paging.Skip)
            .Take(paging.PageSize)
            .Select(u => new
            {
                u.Id,
                u.Mobile,
                u.FirstName,
                u.LastName,
                u.NationalCode,
                u.Role,
                u.IsProfileComplete,
                u.CreatedAt
            })
            .ToListAsync(cancellationToken);

        var ids = users.Select(u => u.Id).ToList();
        var stats = await db.Requests
            .AsNoTracking()
            .Where(r => ids.Contains(r.UserId))
            .GroupBy(r => r.UserId)
            .Select(group => new
            {
                UserId = group.Key,
                Count = group.Count(),
                Last = group.Max(r => r.CreatedAt)
            })
            .ToListAsync(cancellationToken);

        var items = users
            .Select(user =>
            {
                var stat = stats.FirstOrDefault(item => item.UserId == user.Id);
                return new AdminUserDto(
                    user.Id,
                    user.Mobile,
                    user.FirstName,
                    user.LastName,
                    $"{user.FirstName} {user.LastName}".Trim(),
                    user.NationalCode,
                    user.Role.ToString(),
                    Labels.Role(user.Role),
                    user.IsProfileComplete,
                    user.CreatedAt,
                    stat?.Count ?? 0,
                    stat?.Last);
            })
            .ToList();

        return new PagedResultDto<AdminUserDto>(items, total, paging.Page, paging.PageSize);
    }

    public async Task<AdminUserDto> UpdateUserRoleAsync(
        Guid actorId,
        string? actorName,
        Guid userId,
        string role,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.TryParse<UserRole>(role, true, out var parsedRole) || !Enum.IsDefined(parsedRole))
        {
            throw AppErrors.BadRequest("نقش انتخاب‌شده معتبر نیست.");
        }

        if (userId == actorId)
        {
            throw AppErrors.BadRequest("نقش حساب خودتان را نمی‌توانید تغییر دهید.");
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            throw AppErrors.NotFound();
        }

        if (user.Role == UserRole.Admin && parsedRole != UserRole.Admin)
        {
            var adminCount = await db.Users.CountAsync(u => u.Role == UserRole.Admin, cancellationToken);
            if (adminCount <= 1)
            {
                throw AppErrors.BadRequest("حداقل یک مدیر سامانه باید باقی بماند.");
            }
        }

        var previous = user.Role;
        if (previous == parsedRole)
        {
            return await BuildUserAsync(userId, cancellationToken);
        }

        user.Role = parsedRole;
        AddAudit(
            actorId,
            actorName,
            "تغییر نقش کاربر",
            nameof(User),
            user.Id.ToString(),
            $"نقش {user.FirstName} {user.LastName} از «{Labels.Role(previous)}» به «{Labels.Role(parsedRole)}» تغییر کرد.");

        await db.SaveChangesAsync(cancellationToken);
        return await BuildUserAsync(userId, cancellationToken);
    }

    public async Task ResetUserPasswordAsync(
        Guid actorId,
        string? actorName,
        Guid userId,
        string password,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 6)
        {
            throw AppErrors.BadRequest("رمز عبور باید حداقل ۶ کاراکتر باشد.");
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            throw AppErrors.NotFound();
        }

        user.PasswordHash = passwordHasher.Hash(password);
        AddAudit(
            actorId,
            actorName,
            "بازنشانی رمز عبور",
            nameof(User),
            user.Id.ToString(),
            $"رمز عبور کاربر {user.FirstName} {user.LastName} ({user.Mobile}) بازنشانی شد.");

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<PagedResultDto<RequestSummaryDto>> GetRequestsAsync(
        string? search,
        string? status,
        string? kind,
        string? paid,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var paging = NormalizePaging(page, pageSize);
        var query = db.WithSummaryDetails().AsNoTracking().AsSplitQuery();

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<RequestStatus>(status, true, out var parsedStatus))
        {
            query = query.Where(r => r.Status == parsedStatus);
        }

        if (!string.IsNullOrWhiteSpace(kind) && Enum.TryParse<RequestKind>(kind, true, out var parsedKind))
        {
            query = query.Where(r => r.Kind == parsedKind);
        }

        if (string.Equals(paid, "paid", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(r => r.IsPaid);
        }
        else if (string.Equals(paid, "unpaid", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(r => !r.IsPaid);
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

        var total = await query.CountAsync(cancellationToken);
        var requests = await query
            .OrderByDescending(r => r.SubmittedAt ?? r.UpdatedAt)
            .Skip(paging.Skip)
            .Take(paging.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResultDto<RequestSummaryDto>(
            requests.Select(r => r.ToSummary()).ToList(),
            total,
            paging.Page,
            paging.PageSize);
    }

    public async Task<RequestDetailDto> GetRequestAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var request = await db.LoadDetailAsync(id, cancellationToken);
        if (request is null)
        {
            throw AppErrors.NotFound();
        }

        return request.ToDetail();
    }

    public async Task<RequestDetailDto> SetRequestStatusAsync(
        Guid actorId,
        string? actorName,
        Guid id,
        AdminSetStatusDto input,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.TryParse<RequestStatus>(input.Status, true, out var status) ||
            status is not (RequestStatus.Rejected or RequestStatus.Archived))
        {
            throw AppErrors.BadRequest("از این بخش فقط رد یا آرشیو درخواست مجاز است.");
        }

        if (status == RequestStatus.Rejected && string.IsNullOrWhiteSpace(input.Note))
        {
            throw AppErrors.BadRequest("علت رد درخواست را وارد کنید.");
        }

        var request = await db.Requests.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (request is null)
        {
            throw AppErrors.NotFound();
        }

        request.Status = status;
        request.UpdatedAt = DateTime.UtcNow;
        if (status == RequestStatus.Rejected)
        {
            request.ReviewNote = input.Note!.Trim();
        }

        var note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim();
        db.RequestEvents.Add(new RequestEvent
        {
            RequestId = request.Id,
            Title = status == RequestStatus.Rejected
                ? "رد درخواست توسط مدیر سامانه"
                : "آرشیو درخواست توسط مدیر سامانه",
            Description = note,
            Actor = actorName
        });

        AddAudit(
            actorId,
            actorName,
            "تغییر وضعیت درخواست",
            nameof(Request),
            request.Id.ToString(),
            $"وضعیت درخواست {request.TrackingCode} به «{Labels.Status(status)}» تغییر کرد.{(note is null ? string.Empty : $" توضیح: {note}")}");

        await db.SaveChangesAsync(cancellationToken);
        await notifications.NotifyCitizenRequestStatusAsync(
            request.Id,
            Labels.Status(status),
            note,
            cancellationToken);

        var detail = await db.LoadDetailAsync(id, cancellationToken);
        return detail!.ToDetail();
    }

    public async Task<List<AdminOfficeDto>> GetOfficesAsync(string? search, CancellationToken cancellationToken = default)
    {
        var query = db.Users
            .AsNoTracking()
            .Where(u => u.Role == UserRole.OfficeManager)
            .Include(u => u.Province)
            .Include(u => u.City)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(u =>
                u.FirstName.Contains(term) ||
                u.LastName.Contains(term) ||
                u.Mobile.Contains(term) ||
                (u.NationalCode != null && u.NationalCode.Contains(term)));
        }

        var offices = await query.OrderBy(u => u.CreatedAt).ToListAsync(cancellationToken);
        if (offices.Count == 0)
        {
            return new List<AdminOfficeDto>();
        }

        var ids = offices.Select(u => u.Id).ToList();
        var requestRows = await db.Requests
            .AsNoTracking()
            .Where(r => r.OfficeId != null && ids.Contains(r.OfficeId.Value))
            .Select(r => new { r.OfficeId, r.Status, r.UpdatedAt })
            .ToListAsync(cancellationToken);

        var ticketCounts = await db.OfficeTickets
            .AsNoTracking()
            .Where(t => ids.Contains(t.OfficeId) && t.Status != TicketStatus.Closed)
            .GroupBy(t => t.OfficeId)
            .Select(group => new { OfficeId = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);

        return offices
            .Select(office =>
            {
                var rows = requestRows.Where(item => item.OfficeId == office.Id).ToList();
                var completed = rows.Count(item =>
                    item.Status is RequestStatus.Completed or RequestStatus.Archived);
                var active = rows.Count(item =>
                    item.Status is not (RequestStatus.Completed or RequestStatus.Rejected or RequestStatus.Archived));
                var lastActivity = rows.Count == 0 ? (DateTime?)null : rows.Max(item => item.UpdatedAt);
                var tickets = ticketCounts.FirstOrDefault(item => item.OfficeId == office.Id)?.Count ?? 0;
                var rate = rows.Count == 0 ? 0 : (int)Math.Round(completed * 100.0 / rows.Count);

                return new AdminOfficeDto(
                    office.Id,
                    $"{office.FirstName} {office.LastName}".Trim(),
                    office.Mobile,
                    office.NationalCode,
                    office.Province?.Name,
                    office.City?.Name,
                    office.Address,
                    office.CreatedAt,
                    rows.Count,
                    active,
                    completed,
                    tickets,
                    rate,
                    lastActivity,
                    office.ProvinceId,
                    office.CityId,
                    office.OfficeCode);
            })
            .ToList();
    }

    public async Task<AdminOfficeDto> CreateOfficeAsync(
        Guid actorId,
        string? actorName,
        AdminCreateOfficeDto input,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(input.FirstName) || string.IsNullOrWhiteSpace(input.LastName))
        {
            throw AppErrors.BadRequest("نام و نام خانوادگی مدیر دفتر الزامی است.");
        }

        var mobile = NormalizeDigits(input.Mobile).Trim();
        if (!MobileRegex.IsMatch(mobile))
        {
            throw AppErrors.BadRequest("شماره همراه معتبر نیست. نمونه صحیح: 09120000000");
        }

        if (string.IsNullOrWhiteSpace(input.Password) || input.Password.Length < 6)
        {
            throw AppErrors.BadRequest("رمز عبور باید حداقل ۶ کاراکتر باشد.");
        }

        if (await db.Users.AnyAsync(u => u.Mobile == mobile, cancellationToken))
        {
            throw AppErrors.BadRequest("این شماره همراه قبلاً برای کاربر دیگری ثبت شده است.");
        }

        await EnsureOfficeLocationAsync(input.ProvinceId, input.CityId, cancellationToken);
        var officeCode = await NormalizeOfficeCodeAsync(input.OfficeCode, null, cancellationToken);

        var office = new User
        {
            Mobile = mobile,
            FirstName = input.FirstName.Trim(),
            LastName = input.LastName.Trim(),
            PasswordHash = passwordHasher.Hash(input.Password),
            NationalCode = string.IsNullOrWhiteSpace(input.NationalCode) ? null : input.NationalCode.Trim(),
            Address = string.IsNullOrWhiteSpace(input.Address) ? null : input.Address.Trim(),
            ProvinceId = input.ProvinceId,
            CityId = input.CityId,
            OfficeCode = officeCode,
            Role = UserRole.OfficeManager,
            IsProfileComplete = true,
            CreatedAt = DateTime.UtcNow
        };

        db.Users.Add(office);

        AddAudit(
            actorId,
            actorName,
            "افزودن دفتر",
            nameof(User),
            office.Id.ToString(),
            $"مدیر دفتر {office.FirstName} {office.LastName} با شماره {office.Mobile} افزوده شد.");

        await db.SaveChangesAsync(cancellationToken);

        var offices = await GetOfficesAsync(null, cancellationToken);
        return offices.First(item => item.Id == office.Id);
    }

    public async Task<AdminOfficeDto> UpdateOfficeAsync(
        Guid actorId,
        string? actorName,
        Guid id,
        AdminUpdateOfficeDto input,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(input.FirstName) || string.IsNullOrWhiteSpace(input.LastName))
        {
            throw AppErrors.BadRequest("نام و نام خانوادگی مدیر دفتر الزامی است.");
        }

        var mobile = NormalizeDigits(input.Mobile).Trim();
        if (!MobileRegex.IsMatch(mobile))
        {
            throw AppErrors.BadRequest("شماره همراه معتبر نیست. نمونه صحیح: 09120000000");
        }

        var office = await db.Users.FirstOrDefaultAsync(u => u.Id == id && u.Role == UserRole.OfficeManager, cancellationToken);
        if (office is null)
        {
            throw AppErrors.NotFound();
        }

        if (await db.Users.AnyAsync(u => u.Mobile == mobile && u.Id != id, cancellationToken))
        {
            throw AppErrors.BadRequest("این شماره همراه قبلاً برای کاربر دیگری ثبت شده است.");
        }

        await EnsureOfficeLocationAsync(input.ProvinceId, input.CityId, cancellationToken);
        var officeCode = await NormalizeOfficeCodeAsync(input.OfficeCode, id, cancellationToken);

        office.FirstName = input.FirstName.Trim();
        office.LastName = input.LastName.Trim();
        office.Mobile = mobile;
        office.NationalCode = string.IsNullOrWhiteSpace(input.NationalCode) ? null : input.NationalCode.Trim();
        office.Address = string.IsNullOrWhiteSpace(input.Address) ? null : input.Address.Trim();
        office.ProvinceId = input.ProvinceId;
        office.CityId = input.CityId;
        office.OfficeCode = officeCode;

        AddAudit(
            actorId,
            actorName,
            "ویرایش دفتر",
            nameof(User),
            office.Id.ToString(),
            $"اطلاعات مدیر دفتر {office.FirstName} {office.LastName} ویرایش شد.");

        await db.SaveChangesAsync(cancellationToken);

        var offices = await GetOfficesAsync(null, cancellationToken);
        return offices.First(item => item.Id == id);
    }

    private async Task<string?> NormalizeOfficeCodeAsync(
        string? code,
        Guid? exceptOfficeId,
        CancellationToken cancellationToken)
    {
        var normalized = NormalizeDigits(code ?? string.Empty).Trim();
        if (normalized.Length == 0)
        {
            return null;
        }

        if (!OfficeCodeRegex.IsMatch(normalized))
        {
            throw AppErrors.BadRequest("کد دفتر باید ۴ رقم باشد.");
        }

        var duplicate = await db.Users.AnyAsync(
            u => u.Role == UserRole.OfficeManager &&
                 u.OfficeCode == normalized &&
                 (exceptOfficeId == null || u.Id != exceptOfficeId),
            cancellationToken);

        if (duplicate)
        {
            throw AppErrors.BadRequest("این کد دفتر قبلاً برای دفتر دیگری ثبت شده است.");
        }

        return normalized;
    }

    private async Task EnsureOfficeLocationAsync(
        int? provinceId,
        int? cityId,
        CancellationToken cancellationToken)
    {
        if (provinceId is null && cityId is null)
        {
            return;
        }

        if (provinceId is not null &&
            !await db.Provinces.AnyAsync(p => p.Id == provinceId, cancellationToken))
        {
            throw AppErrors.BadRequest("استان انتخاب‌شده معتبر نیست.");
        }

        if (cityId is null)
        {
            return;
        }

        var city = await db.Cities.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == cityId, cancellationToken);

        if (city is null)
        {
            throw AppErrors.BadRequest("شهر انتخاب‌شده معتبر نیست.");
        }

        if (provinceId is not null && city.ProvinceId != provinceId)
        {
            throw AppErrors.BadRequest("شهر انتخاب‌شده در استان انتخابی نیست.");
        }
    }

    public async Task<PagedResultDto<AuditLogDto>> GetAuditAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var paging = NormalizePaging(page, pageSize);
        var query = db.AuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(log =>
                log.ActorName.Contains(term) ||
                log.Action.Contains(term) ||
                log.EntityType.Contains(term) ||
                (log.Details != null && log.Details.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(log => log.CreatedAt)
            .Skip(paging.Skip)
            .Take(paging.PageSize)
            .Select(log => new AuditLogDto(
                log.Id,
                log.ActorId,
                log.ActorName,
                log.Action,
                log.EntityType,
                log.EntityId,
                log.Details,
                log.CreatedAt))
            .ToListAsync(cancellationToken);

        return new PagedResultDto<AuditLogDto>(items, total, paging.Page, paging.PageSize);
    }

    private async Task<AdminUserDto> BuildUserAsync(Guid id, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (user is null)
        {
            throw AppErrors.NotFound();
        }

        var count = await db.Requests.CountAsync(r => r.UserId == id, cancellationToken);
        var last = await db.Requests
            .Where(r => r.UserId == id)
            .MaxAsync(r => (DateTime?)r.CreatedAt, cancellationToken);

        return new AdminUserDto(
            user.Id,
            user.Mobile,
            user.FirstName,
            user.LastName,
            $"{user.FirstName} {user.LastName}".Trim(),
            user.NationalCode,
            user.Role.ToString(),
            Labels.Role(user.Role),
            user.IsProfileComplete,
            user.CreatedAt,
            count,
            last);
    }

    private void AddAudit(
        Guid actorId,
        string? actorName,
        string action,
        string entityType,
        string entityId,
        string? details)
    {
        db.AuditLogs.Add(new AuditLog
        {
            ActorId = actorId,
            ActorName = string.IsNullOrWhiteSpace(actorName) ? "مدیر سامانه" : actorName.Trim(),
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Details = details,
            CreatedAt = DateTime.UtcNow
        });
    }

    private static (int Page, int PageSize, int Skip) NormalizePaging(int page, int pageSize)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        return (page, pageSize, (page - 1) * pageSize);
    }

    private static string NormalizeDigits(string? value) =>
        (value ?? string.Empty)
            .Replace("۰", "0").Replace("۱", "1").Replace("۲", "2").Replace("۳", "3").Replace("۴", "4")
            .Replace("۵", "5").Replace("۶", "6").Replace("۷", "7").Replace("۸", "8").Replace("۹", "9");
}
