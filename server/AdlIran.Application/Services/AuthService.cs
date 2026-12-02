using System.Text.RegularExpressions;
using AdlIran.Application.Abstractions;
using AdlIran.Application.Common;
using AdlIran.Application.Contracts;
using AdlIran.Domain;
using Microsoft.EntityFrameworkCore;

namespace AdlIran.Application.Services;

public class AuthService(IApplicationDbContext db, IJwtService jwt, IPasswordHasher passwordHasher)
{
    private static readonly Regex MobileRegex = new("^09\\d{9}$", RegexOptions.Compiled);

    public async Task<RequestCodeResultDto> RequestCodeAsync(string? mobileValue, CancellationToken cancellationToken = default)
    {
        var mobile = NormalizeMobile(mobileValue);
        if (!MobileRegex.IsMatch(mobile))
        {
            throw AppErrors.BadRequest("شماره همراه معتبر نیست. نمونه صحیح: 09121234567");
        }

        var exists = await db.Users.AnyAsync(u => u.Mobile == mobile, cancellationToken);
        return new RequestCodeResultDto(
            mobile,
            exists,
            "123456",
            120,
            "کد تأیید به شماره همراه شما ارسال شد.");
    }

    public async Task<AuthResultDto> VerifyCodeAsync(string? mobileValue, string code, CancellationToken cancellationToken = default)
    {
        var mobile = NormalizeMobile(mobileValue);
        if (!MobileRegex.IsMatch(mobile))
        {
            throw AppErrors.BadRequest("شماره همراه معتبر نیست.");
        }

        if (code.Trim() != "123456")
        {
            throw AppErrors.BadRequest("کد تأیید نادرست است. کد آزمایشی: 123456");
        }

        var user = await db.Users
            .Include(u => u.Province)
            .Include(u => u.City)
            .FirstOrDefaultAsync(u => u.Mobile == mobile, cancellationToken);

        if (user is null)
        {
            user = new User
            {
                Mobile = mobile,
                IsProfileComplete = false,
                Role = UserRole.Citizen
            };
            db.Users.Add(user);
            await db.SaveChangesAsync(cancellationToken);
        }

        if (user.Role is UserRole.Admin or UserRole.OfficeManager)
        {
            throw AppErrors.BadRequest("ورود مدیران سامانه و دفاتر فقط با رمز عبور امکان‌پذیر است.");
        }

        var token = jwt.CreateToken(user);
        return new AuthResultDto(token, user.ToDto(), !user.IsProfileComplete);
    }

    public async Task<AuthResultDto> LoginWithPasswordAsync(string? mobileValue, string password, CancellationToken cancellationToken = default)
    {
        var mobile = NormalizeMobile(mobileValue);
        var user = await db.Users
            .Include(u => u.Province)
            .Include(u => u.City)
            .FirstOrDefaultAsync(u => u.Mobile == mobile, cancellationToken);

        if (user?.PasswordHash is null || !passwordHasher.Verify(password, user.PasswordHash))
        {
            throw AppErrors.Unauthorized("شماره همراه یا رمز عبور نادرست است.");
        }

        if (passwordHasher.NeedsRehash(user.PasswordHash))
        {
            user.PasswordHash = passwordHasher.Hash(password);
            await db.SaveChangesAsync(cancellationToken);
        }

        var token = jwt.CreateToken(user);
        return new AuthResultDto(token, user.ToDto(), !user.IsProfileComplete);
    }

    public async Task<UserDto> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await db.Users
            .Include(u => u.Province)
            .Include(u => u.City)
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null)
        {
            throw AppErrors.NotFound();
        }

        return user.ToDto();
    }

    public async Task<UserDto> UpdateProfileAsync(Guid userId, ProfileDto request, CancellationToken cancellationToken = default)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            throw AppErrors.NotFound();
        }

        if (string.IsNullOrWhiteSpace(request.FirstName) || string.IsNullOrWhiteSpace(request.LastName))
        {
            throw AppErrors.BadRequest("نام و نام خانوادگی الزامی است.");
        }

        if (request.ProvinceId is null || request.CityId is null)
        {
            throw AppErrors.BadRequest("استان و شهر را انتخاب کنید.");
        }

        user.FirstName = request.FirstName.Trim();
        user.LastName = request.LastName.Trim();
        user.NationalCode = request.NationalCode;
        user.FatherName = request.FatherName;
        user.Gender = request.Gender;
        user.BirthDate = request.BirthDate;
        user.Address = request.Address;
        user.PostalCode = request.PostalCode;
        user.ProvinceId = request.ProvinceId;
        user.CityId = request.CityId;
        user.IsProfileComplete = true;

        await db.SaveChangesAsync(cancellationToken);

        var saved = await db.Users
            .Include(u => u.Province)
            .Include(u => u.City)
            .FirstAsync(u => u.Id == userId, cancellationToken);

        return saved.ToDto();
    }

    private static string NormalizeMobile(string? value) =>
        (value ?? string.Empty)
            .Replace("۰", "0").Replace("۱", "1").Replace("۲", "2").Replace("۳", "3").Replace("۴", "4")
            .Replace("۵", "5").Replace("۶", "6").Replace("۷", "7").Replace("۸", "8").Replace("۹", "9")
            .Trim();
}
