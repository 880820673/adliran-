using AdlIran.Domain;

namespace AdlIran.Application.Common;

/// <summary>مهلت‌های زمانی مشترک میان سرویس‌های درخواست، کارتابل و دفتر.</summary>
public static class RequestDeadlines
{
    /// <summary>مهلت پیش‌فرض دفتر قضایی (و تیکت‌ها) برای بررسی درخواست.</summary>
    public static readonly TimeSpan OfficeResponse = TimeSpan.FromHours(48);

    /// <summary>مهلت بررسی درخواست‌های فوری.</summary>
    public static readonly TimeSpan UrgentResponse = TimeSpan.FromHours(2);

    /// <summary>
    /// مهلت دفتر قضایی برای بررسی هر نوع درخواست (بین ۲ تا ۸ ساعت)؛
    /// درخواست‌های فوری کوتاه‌ترین مهلت را دارند.
    /// </summary>
    public static TimeSpan For(RequestKind kind, bool isUrgent)
    {
        if (isUrgent)
        {
            return UrgentResponse;
        }

        return kind switch
        {
            RequestKind.Dadkhast => TimeSpan.FromHours(8),
            RequestKind.Ekharnameh => TimeSpan.FromHours(6),
            RequestKind.Shekvaieh => TimeSpan.FromHours(6),
            RequestKind.Layeh => TimeSpan.FromHours(4),
            _ => UrgentResponse
        };
    }
}
