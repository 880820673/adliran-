using System.Globalization;
using AdlIran.Api.Extensions;
using AdlIran.Application.Services;
using AdlIran.Domain;

namespace AdlIran.Api.Endpoints;

public static class VerificationEndpoints
{
    public static void MapVerificationEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/verification")
            .RequireAuthorization()
            .WithTags("Verification");

        group.MapGet("/me", async (HttpContext context, VerificationService verification, CancellationToken cancellationToken) =>
            Results.Ok(await verification.GetStatusAsync(context.User.GetUserId(), cancellationToken)));

        group.MapPost("/submit", async (HttpContext context, VerificationService verification, CancellationToken cancellationToken) =>
        {
            if (!context.Request.HasFormContentType)
            {
                return Results.BadRequest(new { message = "فرم ارسال نشده است." });
            }

            var form = await context.Request.ReadFormAsync(cancellationToken);
            var card = form.Files.GetFile("card");
            var selfie = form.Files.GetFile("selfie");
            if (card is null || selfie is null)
            {
                return Results.BadRequest(new { message = "تصویر کارت ملی و تصویر چهره الزامی است." });
            }

            double? score = null;
            if (double.TryParse(form["score"], NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedScore))
            {
                score = parsedScore;
            }

            await using var cardStream = card.OpenReadStream();
            await using var selfieStream = selfie.OpenReadStream();

            var result = await verification.SubmitAsync(
                context.User.GetUserId(),
                card.FileName,
                card.Length,
                cardStream,
                selfie.FileName,
                selfie.Length,
                selfieStream,
                score,
                form["liveness"],
                cancellationToken);

            return Results.Ok(result);
        });

        group.MapGet("/files/{id:guid}/{kind}", async (
            Guid id,
            string kind,
            HttpContext context,
            VerificationService verification,
            CancellationToken cancellationToken) =>
        {
            var file = await verification.OpenFileAsync(
                context.User.GetUserId(),
                context.User.IsAdmin(),
                id,
                kind,
                cancellationToken);

            if (file is null)
            {
                return Results.NotFound();
            }

            context.Response.Headers.CacheControl = "private, no-store";
            return Results.File(file.Value.Stream, file.Value.ContentType);
        });

        var admin = app.MapGroup("/api/admin/verifications")
            .RequireAuthorization("Admin")
            .WithTags("Admin");

        admin.MapGet("", async (
            VerificationService verification,
            CancellationToken cancellationToken,
            string? status = null,
            int page = 1,
            int pageSize = 20) =>
            Results.Ok(await verification.GetAdminListAsync(status, page, pageSize, cancellationToken)));

        admin.MapGet("/{id:guid}", async (
            Guid id,
            VerificationService verification,
            CancellationToken cancellationToken) =>
            Results.Ok(await verification.GetAdminAsync(id, cancellationToken)));

        admin.MapPost("/{id:guid}/decision", async (
            Guid id,
            VerificationDecisionRequest request,
            HttpContext context,
            VerificationService verification,
            CancellationToken cancellationToken) =>
            Results.Ok(await verification.DecideAsync(
                context.User.GetUserId(),
                context.User.Identity?.Name,
                id,
                request.Approve,
                request.Note,
                cancellationToken)));
    }

    public record VerificationDecisionRequest(bool Approve, string? Note);
}
