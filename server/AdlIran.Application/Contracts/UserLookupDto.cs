namespace AdlIran.Application.Contracts;

/// <summary>نتیجهٔ جست‌وجوی کاربر با کد ملی برای انتخاب طرف‌های سند.</summary>
public record UserLookupDto(
    string NationalCode,
    bool Found,
    bool Verified,
    string? FirstName,
    string? LastName,
    string? FullName,
    string? Mobile,
    string? IdentityStatusLabel);
