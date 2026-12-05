using AdlIran.Application.Abstractions;
using AdlIran.Application.Common;
using AdlIran.Application.Contracts;
using AdlIran.Domain;
using Microsoft.EntityFrameworkCore;

namespace AdlIran.Application.Services;

/// <summary>
/// تأیید هویت با کارت ملی و تطبیق چهرهٔ زنده.
/// تصاویر در فضای خصوصی ذخیره و فقط برای مالک و مدیران قابل مشاهده‌اند.
/// </summary>
public class VerificationService(IApplicationDbContext db, IPrivateFileStorage storage)
{
    private const long MaxFileSize = 6 * 1024 * 1024;
    private static readonly string[] AllowedExtensions = [".jpg", ".jpeg", ".png"];

    public async Task<VerificationStatusDto> GetStatusAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw AppErrors.NotFound();

        var last = await db.IdentityVerifications
            .AsNoTracking()
            .Where(v => v.UserId == userId)
            .OrderByDescending(v => v.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        return new VerificationStatusDto(
            user.IdentityStatus.ToString(),
            Labels.IdentityStatusLabel(user.IdentityStatus),
            last?.Score,
            last?.CreatedAt,
            last?.ReviewedAt,
            last?.Note,
            user.IdentityStatus is IdentityStatus.Unverified or IdentityStatus.Rejected);
    }

    public async Task<VerificationSubmitResultDto> SubmitAsync(
        Guid userId,
        string cardFileName,
        long cardLength,
        Stream cardContent,
        string selfieFileName,
        long selfieLength,
        Stream selfieContent,
        double? score,
        string? liveness,
        CancellationToken cancellationToken = default)
    {
        var user = await db.Users
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw AppErrors.NotFound();

        if (string.IsNullOrWhiteSpace(user.NationalCode))
        {
            throw AppErrors.BadRequest("برای تأیید هویت، ابتدا کد ملی خود را در پروفایل ثبت کنید.");
        }

        if (user.IdentityStatus == IdentityStatus.Verified)
        {
            throw AppErrors.BadRequest("هویت شما قبلاً تأیید شده است.");
        }

        ValidateFile(cardFileName, cardLength);
        ValidateFile(selfieFileName, selfieLength);

        var card = await storage.SaveAsync(cardContent, cardFileName, cancellationToken);
        var selfie = await storage.SaveAsync(selfieContent, selfieFileName, cancellationToken);

        var pending = await db.IdentityVerifications
            .Where(v => v.UserId == userId && v.Status == IdentityStatus.Pending)
            .OrderByDescending(v => v.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        IdentityVerification entity;
        if (pending is not null)
        {
            storage.Delete(pending.CardImage);
            storage.Delete(pending.SelfieImage);
            entity = pending;
            entity.CreatedAt = DateTime.UtcNow;
        }
        else
        {
            entity = new IdentityVerification { UserId = userId };
            db.IdentityVerifications.Add(entity);
        }

        entity.Status = IdentityStatus.Pending;
        entity.CardImage = card.StoredName;
        entity.SelfieImage = selfie.StoredName;
        entity.Score = score is null ? null : Math.Round(Math.Clamp(score.Value, 0, 1), 3);
        entity.LivenessData = Truncate(liveness, 4000);
        entity.Note = null;
        entity.ReviewedBy = null;
        entity.ReviewerName = null;
        entity.ReviewedAt = null;

        user.IdentityStatus = IdentityStatus.Pending;
        user.IdentityVerifiedAt = null;

        await db.SaveChangesAsync(cancellationToken);

        return new VerificationSubmitResultDto(entity.Id, entity.Status.ToString(), Labels.IdentityStatusLabel(entity.Status));
    }

    public async Task<(Stream Stream, string ContentType)?> OpenFileAsync(
        Guid requesterId,
        bool isAdmin,
        Guid verificationId,
        string kind,
        CancellationToken cancellationToken = default)
    {
        var entity = await db.IdentityVerifications
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == verificationId, cancellationToken);

        if (entity is null || (!isAdmin && entity.UserId != requesterId))
        {
            return null;
        }

        var storedName = kind switch
        {
            "card" => entity.CardImage,
            "selfie" => entity.SelfieImage,
            _ => null
        };

        var stream = storage.OpenRead(storedName);
        return stream is null ? null : (stream, storage.ContentTypeOf(storedName));
    }

    public async Task<PagedResultDto<AdminVerificationDto>> GetAdminListAsync(
        string? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = db.IdentityVerifications
            .AsNoTracking()
            .Include(v => v.User)
            .AsQueryable();

        if (Enum.TryParse<IdentityStatus>(status, true, out var parsed))
        {
            query = query.Where(v => v.Status == parsed);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(v => v.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResultDto<AdminVerificationDto>(
            items.Select(ToAdminDto).ToList(),
            total,
            page,
            pageSize);
    }

    public async Task<AdminVerificationDto> GetAdminAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await db.IdentityVerifications
            .AsNoTracking()
            .Include(v => v.User)
            .FirstOrDefaultAsync(v => v.Id == id, cancellationToken)
            ?? throw AppErrors.NotFound();

        return ToAdminDto(entity);
    }

    public async Task<AdminVerificationDto> DecideAsync(
        Guid adminId,
        string? adminName,
        Guid id,
        bool approve,
        string? note,
        CancellationToken cancellationToken = default)
    {
        var entity = await db.IdentityVerifications
            .Include(v => v.User)
            .FirstOrDefaultAsync(v => v.Id == id, cancellationToken)
            ?? throw AppErrors.NotFound();

        if (entity.Status != IdentityStatus.Pending)
        {
            throw AppErrors.BadRequest("این درخواست قبلاً بررسی شده است.");
        }

        var reviewer = string.IsNullOrWhiteSpace(adminName) ? "مدیر سامانه" : adminName.Trim();

        entity.Status = approve ? IdentityStatus.Verified : IdentityStatus.Rejected;
        entity.ReviewedBy = adminId;
        entity.ReviewerName = reviewer;
        entity.ReviewedAt = DateTime.UtcNow;
        entity.Note = Truncate(note, 1000);

        if (entity.User is not null)
        {
            entity.User.IdentityStatus = entity.Status;
            entity.User.IdentityVerifiedAt = approve ? DateTime.UtcNow : null;
        }

        db.AuditLogs.Add(new AuditLog
        {
            ActorId = adminId,
            ActorName = reviewer,
            Action = approve ? "تأیید هویت" : "رد تأیید هویت",
            EntityType = nameof(IdentityVerification),
            EntityId = entity.Id.ToString(),
            Details = approve
                ? "تأیید هویت با تطبیق چهره و کارت ملی."
                : $"رد تأیید هویت{(string.IsNullOrWhiteSpace(note) ? "." : $": {note.Trim()}")}",
            CreatedAt = DateTime.UtcNow
        });

        await db.SaveChangesAsync(cancellationToken);

        return ToAdminDto(entity);
    }

    private static void ValidateFile(string fileName, long length)
    {
        if (length <= 0)
        {
            throw AppErrors.BadRequest("تصویر ارسال نشده است.");
        }

        if (length > MaxFileSize)
        {
            throw AppErrors.BadRequest("حجم هر تصویر باید کمتر از ۶ مگابایت باشد.");
        }

        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension))
        {
            throw AppErrors.BadRequest("فقط تصویر JPG یا PNG مجاز است.");
        }
    }

    private static AdminVerificationDto ToAdminDto(IdentityVerification entity) => new(
        entity.Id,
        entity.UserId,
        entity.User is null ? string.Empty : $"{entity.User.FirstName} {entity.User.LastName}".Trim(),
        entity.User?.Mobile ?? string.Empty,
        entity.User?.NationalCode,
        entity.Status.ToString(),
        Labels.IdentityStatusLabel(entity.Status),
        entity.Score,
        $"/api/verification/files/{entity.Id}/card",
        $"/api/verification/files/{entity.Id}/selfie",
        entity.CreatedAt,
        entity.ReviewedAt,
        entity.ReviewerName,
        entity.Note);

    private static string? Truncate(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length <= max ? trimmed : trimmed[..max];
    }
}
