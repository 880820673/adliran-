using AdlIran.Application.Abstractions;
using AdlIran.Application.Common;
using AdlIran.Application.Contracts;

namespace AdlIran.Application.Services;

/// <summary>
/// دستیار حقوقی هوشمند: پاسخ‌گویی اولیه بر اساس مدل زبانی سازگار با OpenAI.
/// </summary>
public class AdvisorService(IAiChatClient ai)
{
    private const int MaxMessages = 12;
    private const int MaxMessageLength = 4000;
    private const int MaxTotalLength = 12000;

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
        CancellationToken cancellationToken = default)
    {
        if (!ai.IsEnabled)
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

        var reply = await ai.CompleteAsync(payload, cancellationToken);
        if (string.IsNullOrWhiteSpace(reply))
        {
            throw new AppException(502, "ارتباط با سرویس هوش مصنوعی برقرار نشد. چند لحظه بعد دوباره تلاش کنید.");
        }

        return new AdvisorChatResponse(reply.Trim());
    }
}
