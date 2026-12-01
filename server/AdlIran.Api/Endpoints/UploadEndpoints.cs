using AdlIran.Api.Data;
using AdlIran.Api.Domain;
using AdlIran.Api.Infrastructure;

namespace AdlIran.Api.Endpoints;

public static class UploadEndpoints
{
    private static readonly string[] AllowedExtensions = [".jpg", ".jpeg", ".png", ".pdf"];
    private const long MaxSize = 5 * 1024 * 1024;

    public static void MapUploadEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/uploads", async (HttpContext context, AppDbContext db, IWebHostEnvironment env) =>
        {
            if (!context.Request.HasFormContentType)
            {
                return Results.BadRequest(new { message = "فایلی برای بارگذاری ارسال نشده است." });
            }

            var form = await context.Request.ReadFormAsync();
            var file = form.Files.FirstOrDefault();
            if (file is null || file.Length == 0)
            {
                return Results.BadRequest(new { message = "فایلی برای بارگذاری ارسال نشده است." });
            }

            if (file.Length > MaxSize)
            {
                return Results.BadRequest(new { message = "حجم فایل باید کمتر از ۵ مگابایت باشد." });
            }

            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!AllowedExtensions.Contains(extension))
            {
                return Results.BadRequest(new { message = "فقط فایل‌های JPG، PNG و PDF مجاز هستند." });
            }

            var uploadsRoot = Path.Combine(env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot"), "uploads");
            Directory.CreateDirectory(uploadsRoot);

            var storedName = $"{Guid.NewGuid():N}{extension}";
            var path = Path.Combine(uploadsRoot, storedName);

            await using (var stream = File.Create(path))
            {
                await file.CopyToAsync(stream);
            }

            var attachment = new Attachment
            {
                UserId = context.User.GetUserId(),
                FileName = Path.GetFileName(file.FileName),
                StoredName = storedName,
                ContentType = file.ContentType ?? "application/octet-stream",
                Size = file.Length,
                Url = $"/uploads/{storedName}"
            };

            db.Attachments.Add(attachment);
            await db.SaveChangesAsync();

            return Results.Ok(attachment.ToDto());
        }).RequireAuthorization().WithTags("Uploads");
    }
}
