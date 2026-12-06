using AdlIran.Api.Extensions;
using AdlIran.Application.Contracts;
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
                form["title"].FirstOrDefault(),
                cancellationToken);

            return Results.Ok(result);
        }).RequireAuthorization().WithTags("Uploads");

        app.MapPut("/api/attachments/{id:guid}/title", async (
            Guid id,
            UpdateAttachmentTitleDto body,
            HttpContext context,
            AttachmentService attachments,
            CancellationToken cancellationToken) =>
        {
            var result = await attachments.UpdateTitleAsync(
                id,
                context.User.GetUserId(),
                body.Title,
                cancellationToken);

            return Results.Ok(result);
        }).RequireAuthorization().WithTags("Uploads");
    }
}
