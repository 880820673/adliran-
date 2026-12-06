using AdlIran.Application.Abstractions;
using AdlIran.Application.Common;
using AdlIran.Application.Contracts;
using AdlIran.Domain;
using Microsoft.EntityFrameworkCore;

namespace AdlIran.Application.Services;

public class AttachmentService(IApplicationDbContext db, IFileStorage fileStorage)
{
    private static readonly string[] AllowedExtensions = [".jpg", ".jpeg", ".png", ".pdf"];
    private const long MaxSize = 5 * 1024 * 1024;

    public async Task<AttachmentDto> UploadAsync(
        Guid userId,
        string fileName,
        string? contentType,
        long length,
        Stream content,
        string? title = null,
        CancellationToken cancellationToken = default)
    {
        if (length == 0)
        {
            throw AppErrors.BadRequest("فایلی برای بارگذاری ارسال نشده است.");
        }

        if (length > MaxSize)
        {
            throw AppErrors.BadRequest("حجم فایل باید کمتر از ۵ مگابایت باشد.");
        }

        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension))
        {
            throw AppErrors.BadRequest("فقط فایل‌های JPG، PNG و PDF مجاز هستند.");
        }

        var stored = await fileStorage.SaveAsync(content, fileName, cancellationToken);

        var attachment = new Attachment
        {
            UserId = userId,
            FileName = Path.GetFileName(fileName),
            StoredName = stored.StoredName,
            ContentType = contentType ?? "application/octet-stream",
            Size = length,
            Url = stored.Url,
            Title = string.IsNullOrWhiteSpace(title) ? null : title.Trim()
        };

        db.Attachments.Add(attachment);
        await db.SaveChangesAsync(cancellationToken);

        return attachment.ToDto();
    }

    public async Task<AttachmentDto> UpdateTitleAsync(
        Guid id,
        Guid userId,
        string? title,
        CancellationToken cancellationToken = default)
    {
        var attachment = await db.Attachments.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);
        if (attachment is null)
        {
            throw AppErrors.NotFound();
        }

        if (attachment.UserId != userId)
        {
            throw AppErrors.Forbidden();
        }

        attachment.Title = string.IsNullOrWhiteSpace(title) ? null : title.Trim();
        await db.SaveChangesAsync(cancellationToken);

        return attachment.ToDto();
    }
}
