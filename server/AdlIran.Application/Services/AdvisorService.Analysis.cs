using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using AdlIran.Application.Abstractions;
using AdlIran.Application.Common;
using AdlIran.Application.Contracts;
using AdlIran.Domain;
using Microsoft.EntityFrameworkCore;

namespace AdlIran.Application.Services;

public partial class AdvisorService
{
    private const int MaxAiAttachments = 4;
    private const long MaxAiAttachmentBytes = 12 * 1024 * 1024;
    private const int AnalysisMaxTokens = 4000;

    private static readonly JsonSerializerOptions AnalysisJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    private const string AnalysisSystemPrompt = """
        تو «مشاور حقوقی هوشمند عدل برتر» هستی و کاربر معمولی بدون سواد حقوقی دارد با تو صحبت می‌کند.
        وظیفهٔ تو: با توجه به شرح سادهٔ کاربر و مدارک پیوست (تصویر یا PDF)، موضوع را تشخیص بده، یکی از چهار نوع سند را انتخاب کن و پیش‌نویس کامل آن را آماده کن تا سامانه به‌صورت خودکار درخواست را تنظیم کند.

        انتخاب نوع سند:
        - «دادخواست» (Dadkhast): شروع دعوای حقوقی مثل مطالبه وجه چک، مطالبه طلب، خلع ید، الزام به تنظیم سند، مطالبه خسارت و... .
        - «اظهارنامه» (Ekharnameh): اخطار رسمی و مطالبه حق پیش از دادخواست یا اعلام رسمی موضوع به طرف مقابل، وقتی رابطهٔ حقوقی وجود دارد.
        - «شکوائیه» (Shekvaieh): شکایت کیفری از جرم‌هایی مثل کلاهبرداری، خیانت در امانت، تهدید، ضرب و جرح، سرقت، توهین و... .
        - «لایحه» (Layeh): دفاع یا توضیح در پرونده‌ای که قبلاً در دادگاه یا دادسرا مطرح است.

        قواعد مهم:
        1) تمام اطلاعات موجود در شرح کاربر و مدارک را دقیق استخراج و استفاده کن. هیچ نام، شماره پرونده، شماره چک، تاریخ یا مبلغی را از خودت نساز؛ اگر نبود در missingInfo بنویس.
        2) فیلد content فقط متن بدنهٔ سند است: شرح واقعه و درخواست پایانی، به فارسی روان، محترمانه و قابل ویرایش. content را مستقیم از متن بدنه شروع کن (مثلاً «به استحضار می‌رساند...» یا «اینجانب ...»). این موارد را هرگز در content ننویس، چون سامانه خودش آن‌ها را از فیلدهای جداگانه در بالای سند اضافه می‌کند: عنوان سند (اظهارنامه/دادخواست/شکوائیه/لایحه)، «ریاست محترم...»، «با سلام و احترام»، نام/کد ملی/شماره تماس/نشانی/شغل/نام پدر طرفین، برچسب‌های «اظهارکننده:»، «مخاطب:»، «خواهان:»، «خوانده:»، «موضوع:» و «شرح:»، و امضای پایانی. خواسته‌ها و دلایل هم در فیلدهای مخصوص خود ثبت می‌شوند؛ آن‌ها را به‌صورت جدول یا فهرست تکراری در content تکرار نکن. از markdown و ستاره و تیترهای تزئینی استفاده نکن؛ متن ساده با خط جدید بنویس.
        3) کاربر سواد حقوقی ندارد؛ در summary با زبان ساده بگو چه سندی انتخاب شده، چرا و قدم بعدی چیست.
        4) برای هر نوع سند، مدارک اجباری قابل فهم تعیین کن که کاربر باید خودش در مرحلهٔ ضمائم بارگذاری کند (حداقل ۱ و حداکثر ۴ مورد). عنوان‌ها کوتاه و روشن باشند؛ مثلاً «مدارک هویتی»، «تصویر چک»، «قرارداد»، «مستندات و دلایل جرم». برای لایحه حتماً مدرکی با عنوان دقیق «رای دادگاه» قرار بده.
        5) برای دادخواست، فهرست خواسته‌ها را در claims پر کن و برای هر خواسته مدارک لازم را در documents همان خواسته بنویس. برای سایر انواع سند claims را خالی بگذار.
        6) برای شکوائیه، موضوعات شکایت را در complaintSubjects پر کن. برای سایر انواع خالی بگذار.
        7) اطلاعات پرونده (caseInfo) را فقط وقتی پر کن که در متن یا مدارک آمده باشد؛ برای لایحه اگر شماره پرونده یا بایگانی موجود بود قرار بده، وگرنه null بگذار.
        8) خروجی تو فقط و فقط یک شیء JSON معتبر است؛ هیچ متن توضیحی قبل یا بعد از آن و هیچ علامت ``` ننویس.

        ساختار دقیق JSON خروجی:
        {
          "kind": "Dadkhast" | "Ekharnameh" | "Shekvaieh" | "Layeh",
          "kindLabel": "دادخواست" | "اظهارنامه" | "شکوائیه" | "لایحه",
          "reason": "دلیل کوتاه و ساده انتخاب این نوع سند (حداکثر ۳۰۰ نویسه)",
          "subject": "موضوع کوتاه سند (حداکثر ۱۲۰ نویسه)",
          "content": "فقط متن بدنهٔ سند (شرح واقعه و درخواست پایانی) بدون عنوان، بدون «ریاست محترم...»، بدون «با سلام و احترام»، بدون مشخصات طرفین و بدون برچسب‌های موضوع/شرح",
          "summary": "توضیح ساده و کوتاه برای کاربر که چه سندی آماده شد و قدم بعدی چیست",
          "defendants": [
            { "name": "نام شخص یا شرکت طرف مقابل", "type": "NaturalIranian" یا "LegalIranian", "nationalCode": "", "mobile": "", "address": "" }
          ],
          "claims": [
            { "subject": "عنوان خواسته", "description": "توضیح کوتاه", "isFinancial": true, "isProperty": false, "amount": null, "documents": ["عنوان مدرک لازم"] }
          ],
          "complaintSubjects": [
            { "subject": "عنوان جرم یا موضوع شکایت", "place": "", "financialLoss": null, "crimeDate": null }
          ],
          "caseInfo": {
            "lookupMode": "FileNumber" یا "ArchiveNumber" یا null,
            "caseNumber": "",
            "caseSubRow": "",
            "archiveNumber": "",
            "category": "GeneralCivil" یا "Family" یا null,
            "courtName": ""
          },
          "requiredDocuments": [
            { "title": "عنوان دقیق مدرک", "reason": "چرا این مدرک لازم است" }
          ],
          "missingInfo": ["اطلاعاتی که کاربر بعداً باید تکمیل کند، به زبان ساده"]
        }
        """;

    public async Task<AdvisorAnalysisResultDto> AnalyzeAsync(
        Guid userId,
        string? actorName,
        AdvisorAnalyzeRequest? request,
        CancellationToken cancellationToken = default)
    {
        if (!_ai.IsEnabled)
        {
            throw new AppException(503, "دستیار هوشمند هنوز پیکربندی نشده است.");
        }

        if (request is null || request.SessionId == Guid.Empty)
        {
            throw AppErrors.BadRequest("نشست مشاوره مشخص نشده است.");
        }

        var session = await _db.AdvisorSessions
            .FirstOrDefaultAsync(s => s.Id == request.SessionId && s.UserId == userId, cancellationToken);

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

        var description = CleanDescription(request.Description) ??
                          BuildDescriptionFromConversation(session) ??
                          session.Description;
        var attachmentIds = (request.AttachmentIds ?? ParseAttachmentIds(session.AttachmentIdsJson))
            .Distinct()
            .Take(8)
            .ToList();

        if (string.IsNullOrWhiteSpace(description) && attachmentIds.Count == 0)
        {
            throw AppErrors.BadRequest("شرح مشکل خود را بنویسید یا حداقل یک مدرک بارگذاری کنید.");
        }

        var attachments = attachmentIds.Count == 0
            ? new List<Attachment>()
            : await _db.Attachments
                .Where(a => a.UserId == userId && attachmentIds.Contains(a.Id))
                .ToListAsync(cancellationToken);

        if (attachments.Count != attachmentIds.Count)
        {
            throw AppErrors.BadRequest("برخی از مدارک انتخاب‌شده معتبر نیستند.");
        }

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        var aiAttachments = BuildAiAttachments(attachments);

        var fileList = attachments.Count == 0
            ? "هیچ فایلی پیوست نشده است."
            : string.Join("\n", attachments.Select((a, i) => $"{i + 1}) {a.Title ?? a.FileName} ({a.FileName}, {a.ContentType})"));

        var userInfo = new StringBuilder();
        userInfo.AppendLine($"نام کاربر (خواهان/اظهارکننده/شاکی/ارائه‌دهنده): {user?.FirstName} {user?.LastName}".Trim());
        if (!string.IsNullOrWhiteSpace(user?.NationalCode))
        {
            userInfo.AppendLine($"کد ملی کاربر: {user.NationalCode}");
        }
        if (!string.IsNullOrWhiteSpace(user?.Mobile))
        {
            userInfo.AppendLine($"شماره تماس کاربر: {user.Mobile}");
        }
        if (!string.IsNullOrWhiteSpace(user?.Address))
        {
            userInfo.AppendLine($"نشانی کاربر: {user.Address}");
        }

        var userPrompt = $"""
            {userInfo}
            شرح سادهٔ کاربر:
            {(string.IsNullOrWhiteSpace(description) ? "کاربر توضیح متنی نداده و فقط مدارک را بارگذاری کرده است." : description)}

            فهرست فایل‌های پیوست:
            {fileList}

            حالا موضوع را تحلیل کن و فقط JSON معتبر مطابق ساختار خواسته‌شده برگردان.
            """;

        var messages = new List<AiChatMessage>
        {
            new("system", AnalysisSystemPrompt),
            new("user", userPrompt)
        };

        var completion = await _ai.CompleteWithAttachmentsAsync(messages, aiAttachments, AnalysisMaxTokens, cancellationToken);
        await RecordAiUsageAsync(userId, session.Id, session.RequestId, "Analysis", completion, cancellationToken);
        var raw = completion?.Text;
        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new AppException(502, "ارتباط با سرویس هوش مصنوعی برقرار نشد. چند لحظه بعد دوباره تلاش کنید.");
        }

        var tokenUsage = ToTokenUsageDto(completion!.Usage);

        var json = ExtractJsonObject(raw);
        AdvisorAiResponse? analysis;
        try
        {
            analysis = JsonSerializer.Deserialize<AdvisorAiResponse>(json, AnalysisJsonOptions);
        }
        catch
        {
            analysis = null;
        }

        if (analysis is null)
        {
            throw new AppException(502, "پاسخ هوش مصنوعی قابل پردازش نبود. دوباره تلاش کنید.");
        }

        var outcome = await CreateDraftFromAnalysisAsync(
            analysis,
            session,
            userId,
            actorName,
            description,
            attachments,
            cancellationToken);

        var result = new AdvisorAnalysisResultDto(
            session.Id,
            outcome.RequestId,
            outcome.TrackingCode,
            outcome.Kind.ToString(),
            Labels.Kind(outcome.Kind),
            outcome.Subject,
            outcome.Summary,
            outcome.Reason,
            outcome.RequiredDocuments,
            outcome.MissingInfo,
            tokenUsage);

        session.Description = description;
        session.AttachmentIdsJson = JsonSerializer.Serialize(attachments.Select(a => a.Id));
        session.RequestId = outcome.RequestId;
        session.Kind = outcome.Kind.ToString();
        session.Summary = outcome.Summary;
        session.AnalyzedAt = DateTime.UtcNow;
        session.ResultJson = JsonSerializer.Serialize(result);
        await _db.SaveChangesAsync(cancellationToken);

        return result;
    }

    private List<AiAttachment> BuildAiAttachments(List<Attachment> attachments)
    {
        var result = new List<AiAttachment>();
        long totalBytes = 0;

        foreach (var attachment in attachments.Take(MaxAiAttachments))
        {
            if (attachment.Size > MaxAiAttachmentBytes || totalBytes + attachment.Size > MaxAiAttachmentBytes)
            {
                continue;
            }

            using var stream = _files.OpenRead(attachment.StoredName);
            if (stream is null)
            {
                continue;
            }

            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            var bytes = memory.ToArray();
            if (bytes.Length == 0)
            {
                continue;
            }

            result.Add(new AiAttachment(attachment.FileName, attachment.ContentType, bytes));
            totalBytes += bytes.Length;
        }

        return result;
    }

    private static string ExtractJsonObject(string raw)
    {
        var text = raw.Trim();
        if (text.StartsWith("```", StringComparison.Ordinal))
        {
            var firstLineEnd = text.IndexOf('\n');
            if (firstLineEnd >= 0)
            {
                text = text[(firstLineEnd + 1)..];
            }

            if (text.EndsWith("```", StringComparison.Ordinal))
            {
                text = text[..^3];
            }
        }

        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        return start >= 0 && end > start ? text[start..(end + 1)] : text;
    }
}