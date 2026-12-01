using System.Text.RegularExpressions;
using AdlIran.Api.Contracts;
using AdlIran.Api.Data;
using AdlIran.Api.Domain;
using AdlIran.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AdlIran.Api.Endpoints;

public static partial class AuthEndpoints
{
    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth");

        group.MapPost("/request-code", async (MobileRequest request, AppDbContext db) =>
        {
            var mobile = NormalizeMobile(request.Mobile);
            if (!MobileRegex().IsMatch(mobile))
            {
                return Results.BadRequest(new { message = "شماره همراه معتبر نیست. نمونه صحیح: 09121234567" });
            }

            var user = await db.Users.FirstOrDefaultAsync(u => u.Mobile == mobile);
            return Results.Ok(new
            {
                mobile,
                exists = user != null,
                devCode = "123456",
                expiresIn = 120,
                message = "کد تأیید به شماره همراه شما ارسال شد."
            });
        });

        group.MapPost("/verify-code", async (VerifyCodeRequest request, AppDbContext db, JwtService jwt) =>
        {
            var mobile = NormalizeMobile(request.Mobile);
            if (!MobileRegex().IsMatch(mobile))
            {
                return Results.BadRequest(new { message = "شماره همراه معتبر نیست." });
            }

            if (request.Code.Trim() != "123456")
            {
                return Results.BadRequest(new { message = "کد تأیید نادرست است. کد آزمایشی: 123456" });
            }

            var user = await db.Users
                .Include(u => u.Province)
                .Include(u => u.City)
                .FirstOrDefaultAsync(u => u.Mobile == mobile);

            if (user is null)
            {
                user = new User
                {
                    Mobile = mobile,
                    IsProfileComplete = false,
                    Role = UserRole.Citizen
                };
                db.Users.Add(user);
                await db.SaveChangesAsync();
            }

            var token = jwt.CreateToken(user);
            return Results.Ok(new AuthResultDto(token, user.ToDto(), !user.IsProfileComplete));
        });

        group.MapPost("/password", async (PasswordLoginRequest request, AppDbContext db, JwtService jwt) =>
        {
            var mobile = NormalizeMobile(request.Mobile);
            var user = await db.Users
                .Include(u => u.Province)
                .Include(u => u.City)
                .FirstOrDefaultAsync(u => u.Mobile == mobile);

            if (user?.PasswordHash is null || user.PasswordHash != PasswordHasher.Hash(request.Password))
            {
                return Results.Json(new { message = "شماره همراه یا رمز عبور نادرست است." }, statusCode: StatusCodes.Status401Unauthorized);
            }

            var token = jwt.CreateToken(user);
            return Results.Ok(new AuthResultDto(token, user.ToDto(), !user.IsProfileComplete));
        });

        group.MapGet("/me", async (HttpContext context, AppDbContext db) =>
        {
            var id = context.User.GetUserId();
            var user = await db.Users
                .Include(u => u.Province)
                .Include(u => u.City)
                .FirstOrDefaultAsync(u => u.Id == id);

            return user is null ? Results.NotFound() : Results.Ok(user.ToDto());
        }).RequireAuthorization();

        group.MapPut("/profile", async (ProfileDto request, HttpContext context, AppDbContext db) =>
        {
            var id = context.User.GetUserId();
            var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id);
            if (user is null)
            {
                return Results.NotFound();
            }

            if (string.IsNullOrWhiteSpace(request.FirstName) || string.IsNullOrWhiteSpace(request.LastName))
            {
                return Results.BadRequest(new { message = "نام و نام خانوادگی الزامی است." });
            }

            if (request.ProvinceId is null || request.CityId is null)
            {
                return Results.BadRequest(new { message = "استان و شهر را انتخاب کنید." });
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

            await db.SaveChangesAsync();

            await db.Entry(user).Reference(u => u.Province).LoadAsync();
            await db.Entry(user).Reference(u => u.City).LoadAsync();

            return Results.Ok(user.ToDto());
        }).RequireAuthorization();
    }

    private static string NormalizeMobile(string? value) =>
        (value ?? string.Empty)
            .Replace("۰", "0").Replace("۱", "1").Replace("۲", "2").Replace("۳", "3").Replace("۴", "4")
            .Replace("۵", "5").Replace("۶", "6").Replace("۷", "7").Replace("۸", "8").Replace("۹", "9")
            .Trim();

    [GeneratedRegex("^09\\d{9}$")]
    private static partial Regex MobileRegex();

    public record MobileRequest(string Mobile);
    public record VerifyCodeRequest(string Mobile, string Code);
    public record PasswordLoginRequest(string Mobile, string Password);
}
