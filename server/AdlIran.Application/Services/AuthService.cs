using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using AdlIran.Application.Abstractions;
using AdlIran.Application.Common;
using AdlIran.Application.Contracts;
using AdlIran.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AdlIran.Application.Services;

public class AuthService(
    IApplicationDbContext db,
    IJwtService jwt,
    IPasswordHasher passwordHasher,
    IBaleMessenger bale,
    ILogger<AuthService> logger)
{
    private static readonly Regex MobileRegex = new("^09\\d{9}$", RegexOptions.Compiled);

    public async Task<RequestCodeResultDto> RequestCodeAsync(string? mobileValue, CancellationToken cancellationToken = default)
    {
        var mobile = NormalizeMobile(mobileValue);
        if (!MobileRegex.IsMatch(mobile))
        {
            throw AppErrors.BadRequest("شماره همراه معتبر نیست. نمونه صحیح: 09121234567");
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Mobile == mobile, cancellationToken);
        var exists = user is not null;

        if (user is not null && bale.IsEnabled && !string.IsNullOrWhiteSpace(user.BaleChatId))
        {
            var sent = await SendBaleLoginCodeAsync(user, cancellationToken);

            if (sent)
            {
                return new RequestCodeResultDto(
                    mobile,
                    true,
                    string.Empty,
                    120,
                    "کد ورود از طریق بله ارسال شد.",
                    "bale");
            }

            logger.LogWarning("Sending Bale login code failed for user {UserId}.", user.Id);

            if (!bale.AllowDemoCodes)
            {
                throw AppErrors.BadRequest("ارسال کد از طریق بله ناموفق بود. لطفاً دوباره تلاش کنید یا با رمز عبور وارد شوید.");
            }
        }

        if (bale.IsEnabled && !bale.AllowDemoCodes
            && (user is null || string.IsNullOrWhiteSpace(user.BaleChatId)))
        {
            throw AppErrors.BadRequest(
                "حساب شما به بله متصل نیست. برای ورود با کد یکبارمصرف، ابتدا از پنل کاربری حساب خود را به بله متصل کنید یا با رمز عبور وارد شوید.");
        }

        return new RequestCodeResultDto(
            mobile,
            exists,
            "123456",
            120,
            "کد تأیید به شماره همراه شما ارسال شد.",
            "demo");
    }

    public async Task<BaleStartResultDto> StartBaleLoginAsync(string? mobileValue, CancellationToken cancellationToken = default)
    {
        var mobile = NormalizeMobile(mobileValue);
        if (!MobileRegex.IsMatch(mobile))
        {
            throw AppErrors.BadRequest("شماره همراه معتبر نیست. نمونه صحیح: 09121234567");
        }

        if (!bale.IsEnabled)
        {
            throw AppErrors.BadRequest("ورود با بله هنوز توسط مدیر سامانه فعال نشده است.");
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Mobile == mobile, cancellationToken);
        if (user is null)
        {
            throw AppErrors.BadRequest("حسابی با این شماره همراه یافت نشد. ابتدا با کد یکبارمصرف ثبت‌نام کنید.");
        }

        if (user.Role == UserRole.Admin)
        {
            throw AppErrors.BadRequest("ورود مدیر سامانه فقط با رمز عبور امکان‌پذیر است.");
        }

        if (!string.IsNullOrWhiteSpace(user.BaleChatId))
        {
            var sent = await SendBaleLoginCodeAsync(user, cancellationToken);
            if (!sent)
            {
                throw AppErrors.BadRequest("ارسال کد از طریق بله ناموفق بود. لطفاً دوباره تلاش کنید.");
            }

            return new BaleStartResultDto(
                "otp",
                null,
                null,
                120,
                "کد ورود از طریق بله ارسال شد.",
                bale.BotUsername);
        }

        var now = DateTime.UtcNow;
        var recentCount = await db.BaleLoginRequests
            .CountAsync(r => r.Mobile == mobile && r.CreatedAt > now.AddMinutes(-10), cancellationToken);

        if (recentCount >= 5)
        {
            throw AppErrors.BadRequest("تعداد درخواست‌های ورود بیش از حد مجاز است. کمی بعد دوباره تلاش کنید.");
        }

        var previous = await db.BaleLoginRequests
            .Where(r => r.Mobile == mobile && r.UsedAt == null && r.ExpiresAt > now)
            .ToListAsync(cancellationToken);

        foreach (var item in previous)
        {
            item.UsedAt = now;
        }

        var code = GenerateCode();
        db.BaleLoginRequests.Add(new BaleLoginRequest
        {
            Mobile = mobile,
            Code = code,
            ExpiresAt = now.AddMinutes(10),
            CreatedAt = now
        });

        await db.SaveChangesAsync(cancellationToken);

        var username = bale.BotUsername;
        var deepLink = username is null ? null : $"https://ble.ir/{username}?start={code}";

        return new BaleStartResultDto(
            "link",
            code,
            deepLink,
            600,
            "برای ورود، کد را در بله برای بازو ارسال کنید.",
            username);
    }

    public async Task<bool> SendBaleLoginCodeAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        return user is not null && await SendBaleLoginCodeAsync(user, cancellationToken);
    }

    private async Task<bool> SendBaleLoginCodeAsync(User user, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(user.BaleChatId))
        {
            return false;
        }

        var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString(CultureInfo.InvariantCulture);
        var now = DateTime.UtcNow;
        await InvalidateLoginCodesAsync(user.Id, now, cancellationToken);

        db.BaleLoginCodes.Add(new BaleLoginCode
        {
            UserId = user.Id,
            CodeHash = passwordHasher.Hash(code),
            ExpiresAt = now.AddMinutes(2),
            CreatedAt = now
        });

        await db.SaveChangesAsync(cancellationToken);

        var sent = await bale.SendMessageAsync(
            user.BaleChatId!,
            $"کد ورود شما به عدل برتر:\n{code}\n\nاین کد ۲ دقیقه اعتبار دارد و نباید در اختیار دیگران قرار گیرد.",
            cancellationToken);

        if (!sent)
        {
            await InvalidateLoginCodesAsync(user.Id, DateTime.UtcNow, cancellationToken);
        }

        return sent;
    }

    public async Task<AuthResultDto> VerifyCodeAsync(string? mobileValue, string code, CancellationToken cancellationToken = default)
    {
        var mobile = NormalizeMobile(mobileValue);
        if (!MobileRegex.IsMatch(mobile))
        {
            throw AppErrors.BadRequest("شماره همراه معتبر نیست.");
        }

        var user = await db.Users
            .Include(u => u.Province)
            .Include(u => u.City)
            .FirstOrDefaultAsync(u => u.Mobile == mobile, cancellationToken);

        var trimmedCode = code.Trim();
        var now = DateTime.UtcNow;
        var usedBaleCode = false;

        if (user is not null)
        {
            var recentCode = await db.BaleLoginCodes
                .Where(c => c.UserId == user.Id && c.CreatedAt > now.AddMinutes(-10))
                .OrderByDescending(c => c.CreatedAt)
                .FirstOrDefaultAsync(cancellationToken);

            if (recentCode is not null)
            {
                if (recentCode.UsedAt is not null)
                {
                    throw AppErrors.BadRequest("این کد قبلاً استفاده شده است. لطفاً کد جدید دریافت کنید.");
                }

                if (recentCode.ExpiresAt <= now)
                {
                    throw AppErrors.BadRequest("کد تأیید منقضی شده است. لطفاً کد جدید دریافت کنید.");
                }

                if (recentCode.Attempts >= 5)
                {
                    throw AppErrors.BadRequest("تعداد تلاش‌های ناموفق بیش از حد مجاز است. لطفاً کد جدید دریافت کنید.");
                }

                if (!passwordHasher.Verify(trimmedCode, recentCode.CodeHash))
                {
                    recentCode.Attempts++;
                    await db.SaveChangesAsync(cancellationToken);
                    throw AppErrors.BadRequest("کد وارد شده صحیح نیست.");
                }

                recentCode.UsedAt = now;
                usedBaleCode = true;
                await db.SaveChangesAsync(cancellationToken);
            }
            else if (!bale.AllowDemoCodes || trimmedCode != "123456")
            {
                throw AppErrors.BadRequest("کد وارد شده صحیح نیست یا منقضی شده است.");
            }
        }
        else if (!bale.AllowDemoCodes || trimmedCode != "123456")
        {
            throw AppErrors.BadRequest("کد وارد شده صحیح نیست یا منقضی شده است.");
        }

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

        if (user.Role == UserRole.Admin)
        {
            throw AppErrors.BadRequest("ورود مدیر سامانه فقط با رمز عبور امکان‌پذیر است.");
        }

        if (user.Role == UserRole.OfficeManager && !usedBaleCode)
        {
            throw AppErrors.BadRequest("ورود مدیر دفتر با کد آزمایشی مجاز نیست؛ از رمز عبور یا دکمهٔ «ورود با بله» استفاده کنید.");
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

    private async Task InvalidateLoginCodesAsync(Guid userId, DateTime now, CancellationToken cancellationToken)
    {
        var previous = await db.BaleLoginCodes
            .Where(c => c.UserId == userId && c.UsedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var item in previous)
        {
            item.UsedAt = now;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static string GenerateCode()
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        Span<char> buffer = stackalloc char[8];
        for (var i = 0; i < buffer.Length; i++)
        {
            buffer[i] = alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
        }

        return new string(buffer);
    }

    private static string NormalizeMobile(string? value) =>
        (value ?? string.Empty)
            .Replace("۰", "0").Replace("۱", "1").Replace("۲", "2").Replace("۳", "3").Replace("۴", "4")
            .Replace("۵", "5").Replace("۶", "6").Replace("۷", "7").Replace("۸", "8").Replace("۹", "9")
            .Trim();
}
