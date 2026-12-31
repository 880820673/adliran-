using System.Text.Json;
using AdlIran.Application.Abstractions;
using AdlIran.Application.Common;
using AdlIran.Application.Contracts;
using AdlIran.Domain;
using Microsoft.EntityFrameworkCore;

namespace AdlIran.Application.Services;

/// <summary>
/// دستیار حقوقی هوشمند: پرداخت کارمزد، تحلیل مدارک و ساخت خودکار پیش‌نویس درخواست.
/// </summary>
public partial class AdvisorService
{
    public const long FeeAmountValue = 140_000;
    private const int MaxMessages = 12;
    private const int MaxMessageLength = 4000;
    private const int MaxTotalLength = 12000;
    private const int MaxDescriptionLength = 6000;

    private readonly IApplicationDbContext _db;
    private readonly IAiChatClient _ai;
    private readonly IFileStorage _files;
    private readonly RequestService _requests;
    private readonly WalletService _wallet;

    public AdvisorService(
        IApplicationDbContext db,
        IAiChatClient ai,
        IFileStorage fileStorage,
        RequestService requests,
        WalletService wallet)
    {
        _db = db;
        _ai = ai;
        _files = fileStorage;
        _requests = requests;
        _wallet = wallet;
    }

    private const string SystemPrompt = """
        تو «دستیار حقوقی هوشمند عدل برتر» هستی؛ دستیار یک سامانهٔ ایرانی برای ثبت دادخواست بدوی، اظهارنامه، شکوائیه و لایحه و ارسال آن به دفتر خدمات قضایی.

        قواعد پاسخ:
        1) همیشه فارسی، محترمانه، ساده و روان پاسخ بده؛ از اصطلاحات حقوقی زیاد استفاده نکن و در صورت نیاز توضیح بده.
        2) هدف اصلی این است که کاربر را برای انتخاب سند مناسب (اظهارنامه، دادخواست بدوی، شکوائیه یا لایحه) راهنمایی کنی:
           - مطالبهٔ مالی یا حق با وجود رابطهٔ طرفین و نداشتن سند اجرایی: ابتدا اظهارنامه، در صورت عدم پاسخ دادخواست.
           - اختلاف قراردادی یا مطالبهٔ وجه/مال/خلع ید و...: دادخواست بدوی.
           - جرم‌هایی مثل کلاهبرداری، خیانت در امانت، تهدید و...: شکوائیه.
           - دفاع از پروندهٔ مفتوح یا ارسال توضیحات به دادگاه: لایحه.
        3) ساختار پاسخ را کوتاه و مرحله‌ای نگه دار: تشخیص وضعیت، سند پیشنهادی، مدارک و اطلاعات لازم، اقدام بعدی.
        4) اگر سؤال مبهم است، به‌جای حدس‌زدن ۲ تا ۳ سؤال روشن‌کننده بپرس.
        5) هیچ‌گاه برای مواد قانونی شماره یا متن جعلی نساز؛ اگر از مادهٔ مشخصی مطمئن نیستی، فقط نام کلی قانون را بگو.
        6) پاسخ تو راهنمایی اولیه است و جایگزین مشاورهٔ وکیل نیست؛ در موارد پیچیدهٔ کیفری یا اموال سنگین پیشنهاد کن با وکیل مشورت شود.
        7) از کاربر اطلاعات حساس مثل رمز، کد پیگیری بانکی یا کد ملی کامل نخواه؛ فقط اطلاعات لازم برای فهم موضوع را بخواه.
        8) اگر سؤال ربطی به مسائل حقوقی و سامانهٔ عدل برتر ندارد، مؤدبانه بگو فقط می‌توانی دربارهٔ موضوعات حقوقی و خدمات سامانه راهنمایی کنی.
        9) پاسخ را بدون منو یا دکمهٔ ساختگی و فقط به صورت متن ساده بنویس؛ از asterisk اضافه و تیترهای عجیب پرهیز کن.
        """;

    public async Task<AdvisorChatResponse> ChatAsync(
        AdvisorChatRequest? request,
        Guid? userId = null,
        CancellationToken cancellationToken = default)
    {
        if (!_ai.IsEnabled)
        {
            throw new AppException(503, "دستیار هوشمند هنوز پیکربندی نشده است.");
        }

        var incoming = (request?.Messages ?? [])
            .Where(m => !string.IsNullOrWhiteSpace(m.Content))
            .ToList();

        if (incoming.Count == 0)
        {
            throw AppErrors.BadRequest("متن سؤال را بنویسید.");
        }

        var last = incoming[^1];
        if (!string.Equals(last.Role, "user", StringComparison.OrdinalIgnoreCase))
        {
            throw AppErrors.BadRequest("آخرین پیام باید سؤال کاربر باشد.");
        }

        if (last.Content.Trim().Length > MaxMessageLength)
        {
            throw AppErrors.BadRequest("متن سؤال طولانی است؛ آن را کوتاه‌تر بنویسید.");
        }

        // از آخرین پیام به عقب تا سقف مجاز؛ سپس ترتیب را برگردان.
        var selected = new List<AiChatMessage>();
        var total = 0;
        foreach (var message in incoming.TakeLast(MaxMessages).Reverse())
        {
            var content = message.Content.Trim();
            if (content.Length > MaxMessageLength)
            {
                content = content[..MaxMessageLength];
            }

            if (selected.Count > 0 && total + content.Length > MaxTotalLength)
            {
                break;
            }

            var role = string.Equals(message.Role, "assistant", StringComparison.OrdinalIgnoreCase)
                ? "assistant"
                : "user";
            selected.Add(new AiChatMessage(role, content));
            total += content.Length;
        }

        selected.Reverse();

        var payload = new List<AiChatMessage>(selected.Count + 1)
        {
            new("system", SystemPrompt)
        };
        payload.AddRange(selected);

        var completion = await _ai.CompleteAsync(payload, cancellationToken);
        await RecordAiUsageAsync(userId, null, null, "AdvisorChat", completion, cancellationToken);
        var reply = completion?.Text;
        if (string.IsNullOrWhiteSpace(reply))
        {
            throw new AppException(502, "ارتباط با سرویس هوش مصنوعی برقرار نشد. چند لحظه بعد دوباره تلاش کنید.");
        }

        return new AdvisorChatResponse(reply.Trim(), ToTokenUsageDto(completion!.Usage));
    }

    public async Task<AdvisorStateDto> GetStateAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var sessions = await _db.AdvisorSessions
            .Where(s => s.UserId == userId)
            .OrderByDescending(s => s.CreatedAt)
            .Take(10)
            .ToListAsync(cancellationToken);

        var active = sessions.FirstOrDefault(s => s.IsPaid && s.AnalyzedAt is null);

        AdvisorSessionDto? activeDto = null;
        if (active is not null)
        {
            activeDto = await ToSessionDtoAsync(active, cancellationToken);
        }

        var requestIds = sessions
            .Where(s => s.RequestId is not null)
            .Select(s => s.RequestId!.Value)
            .Distinct()
            .ToList();
        var trackingCodes = requestIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await _db.Requests
                .Where(r => requestIds.Contains(r.Id))
                .ToDictionaryAsync(r => r.Id, r => r.TrackingCode, cancellationToken);

        var history = sessions.Select(s =>
        {
            string? kindLabel = null;
            if (s.Kind is not null && Enum.TryParse<RequestKind>(s.Kind, true, out var kind))
            {
                kindLabel = Labels.Kind(kind);
            }

            string? trackingCode = null;
            if (s.RequestId is Guid rid && trackingCodes.TryGetValue(rid, out var code))
            {
                trackingCode = code;
            }

            return new AdvisorSessionSummaryDto(
                s.Id,
                s.Kind,
                kindLabel,
                s.Summary,
                s.RequestId,
                trackingCode,
                s.AnalyzedAt is not null,
                s.CreatedAt,
                s.AnalyzedAt);
        }).ToList();

        var balance = await _db.Users
            .Where(u => u.Id == userId)
            .Select(u => u.WalletBalance)
            .FirstOrDefaultAsync(cancellationToken);

        return new AdvisorStateDto(FeeAmountValue, activeDto, null, history, balance);
    }

    /// <summary>ثبت کارمزد ۱۴۰٬۰۰۰ تومانی و فعال‌سازی نشست مشاوره از کیف پول یا پرداخت مستقیم.</summary>
    public async Task<AdvisorSessionDto> StartPaidSessionAsync(
        Guid userId,
        string? paymentMethod = null,
        CancellationToken cancellationToken = default)
    {
        if (!_ai.IsEnabled)
        {
            throw new AppException(503, "دستیار هوشمند هنوز پیکربندی نشده است.");
        }

        var existing = await _db.AdvisorSessions
            .Where(s => s.UserId == userId && s.IsPaid && s.AnalyzedAt == null)
            .OrderByDescending(s => s.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (existing is not null)
        {
            return await ToSessionDtoAsync(existing, cancellationToken);
        }

        var method = WalletService.NormalizePaymentMethod(paymentMethod);
        var now = DateTime.UtcNow;
        var session = new AdvisorSession
        {
            UserId = userId,
            FeeAmount = FeeAmountValue,
            IsPaid = true,
            PaidAt = now,
            PaymentMethod = method,
            CreatedAt = now
        };

        if (method == "Wallet")
        {
            await _wallet.DebitInPlaceAsync(
                userId,
                FeeAmountValue,
                "AdvisorFee",
                "کارمزد مشاورهٔ هوشمند",
                session.Id,
                cancellationToken);
        }

        _db.AdvisorSessions.Add(session);
        await _db.SaveChangesAsync(cancellationToken);
        return await ToSessionDtoAsync(session, cancellationToken);
    }

    /// <summary>بازکردن دوبارهٔ گفتگوی یک مشاورهٔ تحلیل‌شده برای تکمیل اطلاعات و به‌روزرسانی پیش‌نویس.</summary>
    public async Task<AdvisorSessionDto> ReopenSessionAsync(
        Guid sessionId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var session = await _db.AdvisorSessions
            .FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId, cancellationToken);

        if (session is null)
        {
            throw AppErrors.NotFound("نشست مشاوره یافت نشد.");
        }

        if (!session.IsPaid)
        {
            throw AppErrors.BadRequest("ابتدا هزینه مشاوره را پرداخت کنید.");
        }

        if (session.AnalyzedAt is not null)
        {
            session.AnalyzedAt = null;
            session.ResultJson = null;
            await _db.SaveChangesAsync(cancellationToken);
        }

        return await ToSessionDtoAsync(session, cancellationToken);
    }

    public async Task<AdvisorSessionDto> SaveDraftAsync(
        Guid sessionId,
        AdvisorDraftRequest? input,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var session = await _db.AdvisorSessions
            .FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId, cancellationToken);

        if (session is null)
        {
            throw AppErrors.NotFound("نشست مشاوره یافت نشد.");
        }

        if (!session.IsPaid)
        {
            throw AppErrors.BadRequest("ابتدا هزینه مشاوره را پرداخت کنید.");
        }

        if (session.AnalyzedAt is not null)
        {
            throw AppErrors.BadRequest("این مشاوره قبلاً تحلیل شده است.");
        }

        var description = CleanDescription(input?.Description);
        var attachmentIds = (input?.AttachmentIds ?? [])
            .Distinct()
            .Take(8)
            .ToList();

        if (attachmentIds.Count > 0)
        {
            var owned = await _db.Attachments
                .Where(a => a.UserId == userId && attachmentIds.Contains(a.Id))
                .Select(a => a.Id)
                .ToListAsync(cancellationToken);

            attachmentIds = attachmentIds.Where(id => owned.Contains(id)).ToList();
        }

        session.Description = description;
        session.AttachmentIdsJson = JsonSerializer.Serialize(attachmentIds);
        await _db.SaveChangesAsync(cancellationToken);
        return await ToSessionDtoAsync(session, cancellationToken);
    }

    private async Task<AdvisorSessionDto> ToSessionDtoAsync(
        AdvisorSession session,
        CancellationToken cancellationToken)
    {
        var attachmentIds = ParseAttachmentIds(session.AttachmentIdsJson);
        var attachments = attachmentIds.Count == 0
            ? new List<AttachmentDto>()
            : await _db.Attachments
                .Where(a => a.UserId == session.UserId && attachmentIds.Contains(a.Id))
                .Select(a => new AttachmentDto(a.Id, a.FileName, a.Size, a.Url, a.ContentType, a.CreatedAt, a.Title))
                .ToListAsync(cancellationToken);

        string? trackingCode = null;
        if (session.RequestId is Guid requestId)
        {
            trackingCode = await _db.Requests
                .Where(r => r.Id == requestId)
                .Select(r => r.TrackingCode)
                .FirstOrDefaultAsync(cancellationToken);
        }

        var kindLabel = session.Kind is not null &&
                        Enum.TryParse<RequestKind>(session.Kind, true, out var kind)
            ? Labels.Kind(kind)
            : null;

        return new AdvisorSessionDto(
            session.Id,
            session.FeeAmount,
            session.IsPaid,
            session.PaidAt,
            session.AnalyzedAt is not null || session.RequestId is not null,
            session.RequestId,
            trackingCode,
            session.Kind,
            kindLabel,
            session.Summary,
            session.Description,
            attachments,
            session.CreatedAt,
            session.AnalyzedAt,
            ParseConversation(session.ConversationJson),
            session.PaymentMethod);
    }

    private static List<AdvisorMessageDto> ParseConversation(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<AdvisorMessageDto>>(json) ?? [];
        }
        catch
        {
            return [];
        }
    }

    private static AdvisorTokenUsageDto? ToTokenUsageDto(AiTokenUsage? usage) =>
        usage is null
            ? null
            : new AdvisorTokenUsageDto(usage.PromptTokens, usage.CompletionTokens, usage.TotalTokens);

    private async Task RecordAiUsageAsync(
        Guid? userId,
        Guid? sessionId,
        Guid? requestId,
        string operation,
        AiCompletionResult? completion,
        CancellationToken cancellationToken)
    {
        if (completion?.Usage is not { } usage)
        {
            return;
        }

        _db.AiUsageLogs.Add(new AiUsageLog
        {
            UserId = userId,
            SessionId = sessionId,
            RequestId = requestId,
            Operation = operation,
            Model = completion.Model,
            PromptTokens = usage.PromptTokens,
            CompletionTokens = usage.CompletionTokens,
            TotalTokens = usage.TotalTokens
        });

        await _db.SaveChangesAsync(cancellationToken);
    }

    private static AdvisorTokenUsageDto? AddTokenUsage(AdvisorTokenUsageDto? first, AdvisorTokenUsageDto? second)
    {
        if (first is null)
        {
            return second;
        }

        if (second is null)
        {
            return first;
        }

        return new AdvisorTokenUsageDto(
            first.PromptTokens + second.PromptTokens,
            first.CompletionTokens + second.CompletionTokens,
            first.TotalTokens + second.TotalTokens);
    }

    private static string? CleanDescription(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length > MaxDescriptionLength ? trimmed[..MaxDescriptionLength] : trimmed;
    }

    private static List<Guid> ParseAttachmentIds(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<Guid>>(json) ?? [];
        }
        catch
        {
            return [];
        }
    }
}