using AdlIran.Application.Abstractions;
using AdlIran.Application.Common;
using AdlIran.Application.Contracts;
using AdlIran.Domain;
using Microsoft.EntityFrameworkCore;

namespace AdlIran.Application.Services;

/// <summary>
/// جست‌وجوی کاربران ثبت‌نام‌شده با کد ملی؛ برای انتخاب خواهان/وکیل/نماینده استفاده می‌شود.
/// فقط کاربری که کد ملی‌اش در سامانه ثبت شده و احراز هویت شده باشد معتبر است.
/// </summary>
public class UserDirectoryService(IApplicationDbContext db)
{
    public async Task<UserLookupDto> LookupByNationalCodeAsync(
        string? nationalCode,
        CancellationToken cancellationToken = default)
    {
        var code = nationalCode?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(code))
        {
            return new UserLookupDto(code, false, false, null, null, null, null, null);
        }

        var user = await db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.NationalCode == code, cancellationToken);

        if (user is null)
        {
            return new UserLookupDto(code, false, false, null, null, null, null, null);
        }

        var fullName = $"{user.FirstName} {user.LastName}".Trim();

        return new UserLookupDto(
            code,
            true,
            user.IdentityStatus == IdentityStatus.Verified,
            user.FirstName,
            user.LastName,
            string.IsNullOrWhiteSpace(fullName) ? null : fullName,
            user.Mobile,
            Labels.IdentityStatusLabel(user.IdentityStatus));
    }
}
