using AdlIran.Api.Extensions;
using AdlIran.Application.Services;

namespace AdlIran.Api.Endpoints;

public static class UploadEndpoints
{
    public static void MapUploadEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/uploads", async (HttpContext context, AttachmentService attachments, CancellationToken cancellationToken) =>
        {
            if (!context.Request.HasFormContentType)
            {
                return Results.BadRequest(new { message = "فایلی برای بارگذاری ارسال نشده است." });
            }

            var form = await context.Request.ReadFormAsync(cancellationToken);
            var file = form.Files.FirstOrDefault();
            if (file is null)
            {
                return Results.BadRequest(new { message = "فایلی برای بارگذاری ارسال نشده است." });
            }

            await using var stream = file.OpenReadStream();
            var result = await attachments.UploadAsync(
                context.User.GetUserId(),
                file.FileName,
                file.ContentType,
                file.Length,
                stream,
                cancellationToken);

            return Results.Ok(result);
        }).RequireAuthorization().WithTags("Uploads");
    }
}
