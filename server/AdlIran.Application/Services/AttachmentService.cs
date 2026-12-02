using AdlIran.Application.Abstractions;
using AdlIran.Application.Common;
using AdlIran.Application.Contracts;
using AdlIran.Domain;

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
            Url = stored.Url
        };

        db.Attachments.Add(attachment);
        await db.SaveChangesAsync(cancellationToken);

        return attachment.ToDto();
    }
}
