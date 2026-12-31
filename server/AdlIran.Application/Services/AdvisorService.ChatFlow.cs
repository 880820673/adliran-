using System.Text;
using System.Text.Json;
using AdlIran.Application.Abstractions;
using AdlIran.Application.Common;
using AdlIran.Application.Contracts;
using AdlIran.Domain;
using Microsoft.EntityFrameworkCore;

namespace AdlIran.Application.Services;

public partial class AdvisorService
{
    private const int MaxConversationStored = 40;
    private const int MaxChatMessageLength = 2000;
    private const int MaxChatHistory = 20;
    private const int ChatMaxTokens = 900;

    private const string IntakeSystemPrompt = """
        تو «مشاور حقوقی هوشمند عدل برتر» هستی و با کاربر معمولی که سواد حقوقی ندارد گفتگو می‌کنی.
        هدف این گفتگو: با پرسیدن سؤال‌های کوتاه و ساده، اطلاعات لازم برای تنظیم یکی از چهار سند (دادخواست، اظهارنامه، شکوائیه یا لایحه) را از کاربر بگیری و وقتی اطلاعات کافی شد اعلام کنی که پیش‌نویس آماده است.

        قواعد گفتگو:
        1) همیشه فارسی، محترمانه، کوتاه و خیلی ساده بنویس؛ مثل توضیح دادن به یک دوست. از اصطلاحات حقوقی سنگین پرهیز کن.
        2) در هر پیام فقط ۱ تا ۲ سؤال کوتاه و مشخص بپرس؛ کاربر را با سؤال‌های زیاد گیج نکن.
        3) اگر هنوز اطلاعات کافی نیست (ready=false)، پاسخ تو حتماً باید با یک سؤال روشن از کاربر تمام شود.
        4) ترتیب جمع‌آوری اطلاعات: اول بفهم چه اتفاقی افتاده و کاربر چه می‌خواهد؛ سپس نام و مشخصات طرف مقابل؛ سپس مبلغ، تاریخ یا مدارک مهم (در حد لزوم)؛ برای لایحه شماره پرونده/بایگانی، شعبه یا مرجع قضایی و موضوع پرونده.
        5) بیشتر از ۳ تا ۴ دور سؤال نکن؛ به‌محض اینکه اطلاعات اصلی برای نوشتن پیش‌نویس موجود بود، ready را true بگذار.
        6) اگر کاربر گفت «نمی‌دانم»، «ندارم» یا «همین‌ها را دارم، بساز» یا چیزی شبیه آن، اصرار نکن و ready را true بگذار.
        7) اگر کاربر مدرکی بارگذاری کرده، در صورت لزوم او را تشویق کن مدارک مهم دیگر را هم بارگذاری کند؛ ولی خواندن عمیق فایل‌ها کار مرحلهٔ بعد است.
        8) هیچ‌گاه شماره ماده یا متن قانون جعلی نساز؛ راهنمایی کلی بده و در موارد پیچیده پیشنهاد مشورت با وکیل کن.
        9) از کاربر رمز، کد پیگیری بانکی یا اطلاعات حساس نخواه؛ کد ملی، نشانی یا تلفن را فقط اگر برای سند لازم بود، مؤدبانه بخواه.
        10) هرگز ادعا نکن که پیش‌نویس ساخته شده؛ ساخت پیش‌نویس را سامانه انجام می‌دهد.
        11) خروجی تو فقط و فقط یک شیء JSON معتبر است؛ هیچ متن اضافه‌ای قبل یا بعد از آن و هیچ علامت ``` ننویس.

        ساختار JSON خروجی:
        {
          "reply": "پاسخ یا سؤال بعدی تو به کاربر (فارسی ساده؛ اگر ready=false حتماً با سؤال تمام شود)",
          "ready": true یا false
        }
        """;

    public async Task<AdvisorIntakeChatResponse> IntakeChatAsync(
        Guid sessionId,
        AdvisorIntakeChatRequest? input,
        Guid userId,
        string? actorName,
        CancellationToken cancellationToken = default)
    {
        if (!_ai.IsEnabled)
        {
            throw new AppException(503, "دستیار هوشمند هنوز پیکربندی نشده است.");
        }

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
            throw AppErrors.BadRequest("این مشاوره قبلاً تحلیل شده است. برای مشاورهٔ جدید دوباره هزینه را پرداخت کنید.");
        }

        var conversation = ParseConversation(session.ConversationJson);
        var message = CleanChatMessage(input?.Message);
        var hasNewMessage = false;
        if (!string.IsNullOrWhiteSpace(message))
        {
            conversation.Add(new AdvisorMessageDto("user", message));
            hasNewMessage = true;
        }

        if (input?.AttachmentIds is { } requestedIds)
        {
            var normalizedIds = await NormalizeOwnedAttachmentIdsAsync(userId, requestedIds, cancellationToken);
            session.AttachmentIdsJson = JsonSerializer.Serialize(normalizedIds);
        }

        var attachmentIds = ParseAttachmentIds(session.AttachmentIdsJson);
        var attachments = await LoadOwnedAttachmentsAsync(userId, attachmentIds, cancellationToken);
        var attachmentDtos = attachments
            .Select(a => new AttachmentDto(a.Id, a.FileName, a.Size, a.Url, a.ContentType, a.CreatedAt, a.Title))
            .ToList();

        if (input?.ForceAnalyze == true)
        {
            if (!conversation.Any(m => string.Equals(m.Role, "user", StringComparison.OrdinalIgnoreCase)) &&
                attachments.Count == 0)
            {
                throw AppErrors.BadRequest("اول کمی از ماجرا بنویسید یا مدرک بارگذاری کنید.");
            }

            SaveConversation(session, conversation);
            await _db.SaveChangesAsync(cancellationToken);

            var forcedDescription = BuildDescriptionFromConversation(session);
            var forcedResult = await AnalyzeAsync(
                userId,
                actorName,
                new AdvisorAnalyzeRequest(sessionId, forcedDescription, attachmentIds),
                cancellationToken);

            return new AdvisorIntakeChatResponse(
                "اطلاعات را بررسی کردم و پیش‌نویس سند آماده شد.",
                true,
                forcedResult,
                attachmentDtos,
                forcedResult.TokenUsage);
        }

        if (!hasNewMessage)
        {
            throw AppErrors.BadRequest("متن پیام را بنویسید.");
        }

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        var systemMessage = BuildIntakeSystemPrompt(session, user, attachments);
        var payload = new List<AiChatMessage>
        {
            new("system", systemMessage)
        };

        foreach (var item in conversation.TakeLast(MaxChatHistory))
        {
            var content = item.Content.Trim();
            if (content.Length == 0)
            {
                continue;
            }

            if (content.Length > MaxChatMessageLength)
            {
                content = content[..MaxChatMessageLength];
            }

            var role = string.Equals(item.Role, "assistant", StringComparison.OrdinalIgnoreCase)
                ? "assistant"
                : "user";
            payload.Add(new AiChatMessage(role, content));
        }

        var completion = await _ai.CompleteAsync(payload, cancellationToken);
        await RecordAiUsageAsync(userId, sessionId, session.RequestId, "Chat", completion, cancellationToken);
        var raw = completion?.Text;
        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new AppException(502, "ارتباط با سرویس هوش مصنوعی برقرار نشد. چند لحظه بعد دوباره تلاش کنید.");
        }

        var chatUsage = ToTokenUsageDto(completion!.Usage);
        var parsed = ParseIntakeReply(raw);
        var reply = parsed.Reply;
        var ready = parsed.Ready;

        conversation.Add(new AdvisorMessageDto("assistant", reply));
        SaveConversation(session, conversation);
        await _db.SaveChangesAsync(cancellationToken);

        if (!ready)
        {
            return new AdvisorIntakeChatResponse(reply, false, null, attachmentDtos, chatUsage);
        }

        try
        {
            var description = BuildDescriptionFromConversation(session);
            var result = await AnalyzeAsync(
                userId,
                actorName,
                new AdvisorAnalyzeRequest(sessionId, description, attachmentIds),
                cancellationToken);

            return new AdvisorIntakeChatResponse(
                reply,
                true,
                result,
                attachmentDtos,
                AddTokenUsage(chatUsage, result.TokenUsage));
        }
        catch (AppException exception)
        {
            var fallback = reply + "\nساخت خودکار پیش‌نویس انجام نشد. لطفاً دوباره دکمهٔ «ساخت پیش‌نویس» را بزنید." +
                           (string.IsNullOrWhiteSpace(exception.Message) ? string.Empty : $" ({exception.Message})");
            return new AdvisorIntakeChatResponse(fallback, false, null, attachmentDtos, chatUsage);
        }
    }

    private static string BuildIntakeSystemPrompt(AdvisorSession session, User? user, List<Attachment> attachments)
    {
        var builder = new StringBuilder(IntakeSystemPrompt);
        builder.AppendLine();
        builder.AppendLine();
        if (!string.IsNullOrWhiteSpace(session.Description))
        {
            builder.AppendLine("توضیح اولیه‌ای که کاربر قبلاً نوشته است:");
            builder.AppendLine(session.Description);
            builder.AppendLine();
        }

        builder.AppendLine("اطلاعات کاربر:");
        var fullName = $"{user?.FirstName} {user?.LastName}".Trim();
        builder.AppendLine($"نام: {(fullName.Length > 0 ? fullName : "نامشخص")}");
        if (!string.IsNullOrWhiteSpace(user?.Mobile))
        {
            builder.AppendLine($"شماره تماس: {user.Mobile}");
        }

        if (!string.IsNullOrWhiteSpace(user?.Address))
        {
            builder.AppendLine($"نشانی: {user.Address}");
        }

        builder.AppendLine("فایل‌های بارگذاری‌شده توسط کاربر:");
        if (attachments.Count == 0)
        {
            builder.AppendLine("هنوز فایلی بارگذاری نشده است.");
        }
        else
        {
            foreach (var attachment in attachments)
            {
                builder.AppendLine($"- {attachment.Title ?? attachment.FileName} ({attachment.FileName})");
            }
        }

        return builder.ToString();
    }

    private static (string Reply, bool Ready) ParseIntakeReply(string raw)
    {
        var json = ExtractJsonObject(raw);
        AdvisorIntakeReply? parsed = null;
        try
        {
            parsed = JsonSerializer.Deserialize<AdvisorIntakeReply>(json, AnalysisJsonOptions);
        }
        catch
        {
            parsed = null;
        }

        if (parsed is null || string.IsNullOrWhiteSpace(parsed.Reply))
        {
            var text = raw.Trim();
            return (text, false);
        }

        return (CleanText(parsed.Reply, 2000) ?? raw.Trim(), parsed.Ready);
    }

    private static string? CleanChatMessage(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length > MaxChatMessageLength ? trimmed[..MaxChatMessageLength] : trimmed;
    }

    private static void SaveConversation(AdvisorSession session, List<AdvisorMessageDto> conversation)
    {
        var trimmed = conversation
            .Where(m => !string.IsNullOrWhiteSpace(m.Content))
            .TakeLast(MaxConversationStored)
            .Select(m => new AdvisorMessageDto(
                string.Equals(m.Role, "assistant", StringComparison.OrdinalIgnoreCase) ? "assistant" : "user",
                CleanChatMessage(m.Content) ?? string.Empty))
            .Where(m => m.Content.Length > 0)
            .ToList();

        session.ConversationJson = JsonSerializer.Serialize(trimmed);
    }

    private static string? BuildDescriptionFromConversation(AdvisorSession session)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(session.Description))
        {
            parts.Add(session.Description.Trim());
        }

        var conversation = ParseConversation(session.ConversationJson);
        foreach (var item in conversation)
        {
            if (string.Equals(item.Role, "user", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(item.Content))
            {
                parts.Add(item.Content.Trim());
            }
        }

        if (parts.Count == 0)
        {
            return null;
        }

        return CleanDescription(string.Join("\n", parts));
    }

    private async Task<List<Guid>> NormalizeOwnedAttachmentIdsAsync(
        Guid userId,
        List<Guid>? requestedIds,
        CancellationToken cancellationToken)
    {
        var ids = (requestedIds ?? [])
            .Distinct()
            .Take(8)
            .ToList();

        if (ids.Count == 0)
        {
            return [];
        }

        var owned = await _db.Attachments
            .Where(a => a.UserId == userId && ids.Contains(a.Id))
            .Select(a => a.Id)
            .ToListAsync(cancellationToken);

        return ids.Where(id => owned.Contains(id)).ToList();
    }

    private async Task<List<Attachment>> LoadOwnedAttachmentsAsync(
        Guid userId,
        List<Guid> ids,
        CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await _db.Attachments
            .Where(a => a.UserId == userId && ids.Contains(a.Id))
            .ToListAsync(cancellationToken);
    }
}