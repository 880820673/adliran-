using AdlIran.Application.Abstractions;
using AdlIran.Application.Common;
using AdlIran.Application.Contracts;
using AdlIran.Domain;
using Microsoft.EntityFrameworkCore;

namespace AdlIran.Application.Services;

/// <summary>موضوعات خواسته که از پنل مدیریت تعریف و در ویزارد استفاده می‌شوند.</summary>
public class ClaimSubjectService(IApplicationDbContext db)
{
    public async Task<List<ClaimSubjectDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var items = await db.ClaimSubjects
            .Include(s => s.Documents)
            .OrderBy(s => s.SortOrder)
            .ThenBy(s => s.Title)
            .ToListAsync(cancellationToken);

        return items.Select(ToDto).ToList();
    }

    public async Task<List<ClaimSubjectDto>> GetActiveAsync(CancellationToken cancellationToken = default)
    {
        var items = await db.ClaimSubjects
            .Include(s => s.Documents)
            .Where(s => s.IsActive)
            .OrderBy(s => s.SortOrder)
            .ThenBy(s => s.Title)
            .ToListAsync(cancellationToken);

        return items.Select(ToDto).ToList();
    }

    public async Task<ClaimSubjectDto> CreateAsync(
        SaveClaimSubjectDto request,
        CancellationToken cancellationToken = default)
    {
        var title = ValidateTitle(request.Title);
        ValidateFlags(request);
        var kinds = ParseKinds(request.Kinds);

        var nextOrder = await db.ClaimSubjects.AnyAsync(cancellationToken)
            ? await db.ClaimSubjects.MaxAsync(s => s.SortOrder, cancellationToken) + 1
            : 0;

        var subject = new ClaimSubject
        {
            Title = title,
            IsFinancial = request.IsFinancial,
            IsProperty = request.IsProperty,
            IsActive = request.IsActive,
            SortOrder = nextOrder
        };

        ApplyKinds(subject, kinds);
        AddDocuments(db, subject, request.Documents);

        db.ClaimSubjects.Add(subject);
        await db.SaveChangesAsync(cancellationToken);

        return ToDto(subject);
    }

    public async Task<ClaimSubjectDto> UpdateAsync(
        Guid id,
        SaveClaimSubjectDto request,
        CancellationToken cancellationToken = default)
    {
        var subject = await db.ClaimSubjects
            .Include(s => s.Documents)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        if (subject is null)
        {
            throw AppErrors.NotFound();
        }

        subject.Title = ValidateTitle(request.Title);
        ValidateFlags(request);
        ApplyKinds(subject, ParseKinds(request.Kinds));
        subject.IsFinancial = request.IsFinancial;
        subject.IsProperty = request.IsProperty;
        subject.IsActive = request.IsActive;

        db.ClaimSubjectDocuments.RemoveRange(subject.Documents);
        subject.Documents.Clear();
        AddDocuments(db, subject, request.Documents);

        await db.SaveChangesAsync(cancellationToken);
        return ToDto(subject);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var subject = await db.ClaimSubjects.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (subject is null)
        {
            throw AppErrors.NotFound();
        }

        db.ClaimSubjects.Remove(subject);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static string ValidateTitle(string? title)
    {
        var value = title?.Trim();
        if (string.IsNullOrWhiteSpace(value))
        {
            throw AppErrors.BadRequest("عنوان موضوع خواسته را وارد کنید.");
        }

        return value.Length > 200 ? value[..200] : value;
    }

    private static void ValidateFlags(SaveClaimSubjectDto request)
    {
        if (!request.IsFinancial && !request.IsProperty)
        {
            throw AppErrors.BadRequest("حداقل یکی از گزینه‌های «موضوع مالی» یا «موضوع ملکی» را انتخاب کنید.");
        }
    }

    private static HashSet<RequestKind> ParseKinds(List<string>? kinds)
    {
        // کلاینت‌های قدیمی که فیلد نوع سند را نمی‌فرستند، دادخواست در نظر گرفته می‌شوند.
        var values = kinds ?? [nameof(RequestKind.Dadkhast)];
        var result = new HashSet<RequestKind>();

        foreach (var value in values)
        {
            if (Enum.TryParse<RequestKind>(value, true, out var kind) && Enum.IsDefined(kind))
            {
                result.Add(kind);
            }
        }

        if (result.Count == 0)
        {
            throw AppErrors.BadRequest("حداقل یکی از اسناد (دادخواست، شکوائیه، لایحه، اظهارنامه) را انتخاب کنید.");
        }

        return result;
    }

    private static void ApplyKinds(ClaimSubject subject, HashSet<RequestKind> kinds)
    {
        subject.ForDadkhast = kinds.Contains(RequestKind.Dadkhast);
        subject.ForShekvaieh = kinds.Contains(RequestKind.Shekvaieh);
        subject.ForLayeh = kinds.Contains(RequestKind.Layeh);
        subject.ForEkharnameh = kinds.Contains(RequestKind.Ekharnameh);
    }

    private static List<string> KindsOf(ClaimSubject subject)
    {
        var kinds = new List<string>(4);
        if (subject.ForDadkhast) kinds.Add(nameof(RequestKind.Dadkhast));
        if (subject.ForShekvaieh) kinds.Add(nameof(RequestKind.Shekvaieh));
        if (subject.ForLayeh) kinds.Add(nameof(RequestKind.Layeh));
        if (subject.ForEkharnameh) kinds.Add(nameof(RequestKind.Ekharnameh));
        return kinds;
    }

    private static void AddDocuments(
        IApplicationDbContext db,
        ClaimSubject subject,
        List<string>? documents)
    {
        var order = 0;
        var titles = (documents ?? [])
            .Select(title => title?.Trim())
            .Where(title => !string.IsNullOrWhiteSpace(title))
            .Select(title => title!.Length > 200 ? title[..200] : title!)
            .Distinct();

        foreach (var title in titles)
        {
            var document = new ClaimSubjectDocument
            {
                SubjectId = subject.Id,
                SortOrder = order++,
                Title = title
            };

            subject.Documents.Add(document);
            // کلید Guid از پیش مقدار دارد؛ بدون Add صریح، EF آن را ویرایش‌شده در نظر می‌گیرد.
            db.ClaimSubjectDocuments.Add(document);
        }
    }

    private static ClaimSubjectDto ToDto(ClaimSubject subject) => new(
        subject.Id,
        subject.Title,
        subject.IsFinancial,
        subject.IsProperty,
        subject.IsActive,
        subject.SortOrder,
        KindsOf(subject),
        subject.Documents.OrderBy(d => d.SortOrder).Select(d => d.Title).ToList());
}
