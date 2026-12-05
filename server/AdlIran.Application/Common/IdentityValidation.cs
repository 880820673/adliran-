namespace AdlIran.Application.Common;

/// <summary>
/// اعتبارسنجی شناسه‌های هویتی ایران (کد ملی، شناسه ملی حقوقی، همراه و کد پستی).
/// </summary>
public static class IdentityValidation
{
    /// <summary>کد ملی ۱۰ رقمی اشخاص حقیقی با رقم کنترلی.</summary>
    public static bool IsValidNationalCode(string? value)
    {
        var code = Normalize(value);
        if (code.Length != 10 || !IsAsciiDigits(code) || AllSame(code))
        {
            return false;
        }

        var sum = 0;
        for (var i = 0; i < 9; i += 1)
        {
            sum += (code[i] - '0') * (10 - i);
        }

        var remainder = sum % 11;
        var check = code[9] - '0';
        return remainder < 2 ? check == remainder : check == 11 - remainder;
    }

    /// <summary>شناسه ملی اشخاص حقوقی ۱۱ رقمی.</summary>
    public static bool IsValidLegalId(string? value)
    {
        var code = Normalize(value);
        return code.Length == 11 && IsAsciiDigits(code) && !AllSame(code);
    }

    /// <summary>شماره همراه ایران: 09 + پیشوند معتبر + هفت رقم.</summary>
    public static bool IsValidMobile(string? value)
    {
        var mobile = Normalize(value);
        return mobile.Length == 11
               && mobile[0] == '0'
               && mobile[1] == '9'
               && mobile[2] is >= '0' and <= '4' or '9'
               && IsAsciiDigits(mobile);
    }

    /// <summary>کد پستی ۱۰ رقمی و غیرتکراری.</summary>
    public static bool IsValidPostalCode(string? value)
    {
        var code = Normalize(value);
        return code.Length == 10 && IsAsciiDigits(code) && !AllSame(code);
    }

    private static string Normalize(string? value) =>
        (value ?? string.Empty)
            .Replace("۰", "0").Replace("۱", "1").Replace("۲", "2").Replace("۳", "3").Replace("۴", "4")
            .Replace("۵", "5").Replace("۶", "6").Replace("۷", "7").Replace("۸", "8").Replace("۹", "9")
            .Replace(" ", string.Empty)
            .Replace("-", string.Empty)
            .Trim();

    private static bool IsAsciiDigits(string value) =>
        value.All(c => c is >= '0' and <= '9');

    private static bool AllSame(string value) =>
        value.Distinct().Count() == 1;
}
