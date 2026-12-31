using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AdlIran.Application.Common;
using AdlIran.Application.Contracts;
using AdlIran.Domain;
using Microsoft.EntityFrameworkCore;

namespace AdlIran.Application.Services;

public partial class AdvisorService
{
    private async Task<AdvisorDraftOutcome> CreateDraftFromAnalysisAsync(
        AdvisorAiResponse analysis,
        AdvisorSession session,
        Guid userId,
        string? actorName,
        string? description,
        List<Attachment> attachments,
        CancellationToken cancellationToken)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        var kind = ResolveKind(analysis);
        var kindLabel = Labels.Kind(kind);

        var subject = CleanText(analysis.Subject, 200);
        if (string.IsNullOrWhiteSpace(subject))
        {
            subject = kind switch
            {
                RequestKind.Dadkhast => "دادخواست بدوی",
                RequestKind.Shekvaieh => "شکوائیه کیفری",
                RequestKind.Layeh => "لایحه",
                _ => "اظهارنامه"
            };
        }

        var rawContent = SanitizeGeneratedContent(CleanText(analysis.Content, 30000));
        if (string.IsNullOrWhiteSpace(rawContent))
        {
            rawContent = CleanText(description, 30000) ?? subject;
        }

        Request? existingDraft = null;
        if (session.RequestId is Guid existingRequestId)
        {
            existingDraft = await _db.Requests
                .FirstOrDefaultAsync(r => r.Id == existingRequestId && r.UserId == userId, cancellationToken);
        }

        var isExistingDraft = existingDraft is not null &&
                              existingDraft.Status == RequestStatus.Draft;

        var reuseExisting = existingDraft is not null &&
                            existingDraft.Kind == kind &&
                            existingDraft.Status == RequestStatus.Draft;

        var replaceExistingDraft = isExistingDraft && existingDraft!.Kind != kind;

        Guid requestId;
        string trackingCode;
        if (reuseExisting)
        {
            requestId = existingDraft!.Id;
            trackingCode = existingDraft.TrackingCode;
        }
        else
        {
            var created = await _requests.CreateRequestAsync(
                new CreateRequestDto(kind, ApplicantType.Self, null, null, null),
                userId,
                actorName,
                cancellationToken);
            requestId = created.Id;
            trackingCode = created.TrackingCode;
        }

        var parties = new List<SavePartyDto>
        {
            BuildPlaintiffParty(user)
        };

        if (kind != RequestKind.Layeh)
        {
            foreach (var defendant in MapDefendants(analysis, user))
            {
                parties.Add(defendant);
            }
        }

        var claims = kind == RequestKind.Dadkhast
            ? MapClaims(analysis, subject)
            : null;

        var complaintSubjects = kind == RequestKind.Shekvaieh
            ? MapComplaintSubjects(analysis, subject)
            : null;

        var caseInfo = MapCaseInfo(analysis, kind);

        await _requests.SaveDetailsAsync(
            requestId,
            new SaveRequestDetailsDto(caseInfo, parties, null, claims, complaintSubjects),
            userId,
            actorName,
            cancellationToken);

        var requiredDocuments = NormalizeRequiredDocuments(analysis, kind, claims);

        var contentAttachmentIds = attachments.Select(a => a.Id).ToList();
        if (reuseExisting)
        {
            var retainedAttachmentIds = await _db.RequestAttachments
                .Where(ra => ra.RequestId == requestId)
                .Select(ra => ra.AttachmentId)
                .ToListAsync(cancellationToken);
            contentAttachmentIds = contentAttachmentIds.Concat(retainedAttachmentIds).Distinct().ToList();
        }

        await _requests.SaveContentAsync(
            requestId,
            new SaveContentDto(
                subject,
                ToHtml(rawContent),
                contentAttachmentIds),
            userId,
            actorName,
            cancellationToken);

        var entity = await _db.Requests.FirstAsync(r => r.Id == requestId, cancellationToken);
        entity.RequiredDocumentsJson = JsonSerializer.Serialize(requiredDocuments.Select(d => d.Title));
        entity.UpdatedAt = DateTime.UtcNow;
        _db.RequestEvents.Add(new RequestEvent
        {
            RequestId = requestId,
            Title = reuseExisting ? "به‌روزرسانی خودکار پیش‌نویس با مشاور هوشمند" : "تنظیم خودکار پیش‌نویس با مشاور هوشمند",
            Description = reuseExisting
                ? $"هوش مصنوعی اطلاعات جدید گفتگو را بررسی کرد و پیش‌نویس «{kindLabel}» و مدارک اجباری آن را به‌روزرسانی کرد."
                : $"هوش مصنوعی نوع سند «{kindLabel}» را تشخیص داد و پیش‌نویس اولیه و مدارک اجباری ضمائم را تنظیم کرد.",
            Actor = actorName
        });
        await _db.SaveChangesAsync(cancellationToken);

        if (replaceExistingDraft)
        {
            await DeleteAbandonedDraftAsync(existingDraft!.Id, cancellationToken);
        }

        var summary = CleanText(analysis.Summary, 1000);
        if (string.IsNullOrWhiteSpace(summary))
        {
            summary = $"سند «{kindLabel}» به‌صورت خودکار برای شما آماده شد. اکنون مدارک لازم را در مرحلهٔ ضمائم بارگذاری کنید.";
        }

        var missing = (analysis.MissingInfo ?? [])
            .Select(item => CleanText(item, 300))
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Select(item => item!)
            .Distinct()
            .Take(8)
            .ToList();

        return new AdvisorDraftOutcome
        {
            RequestId = requestId,
            TrackingCode = trackingCode,
            Kind = kind,
            Subject = subject,
            Summary = summary,
            Reason = CleanText(analysis.Reason, 500),
            RequiredDocuments = requiredDocuments,
            MissingInfo = missing
        };
    }

    private async Task DeleteAbandonedDraftAsync(Guid requestId, CancellationToken cancellationToken)
    {
        var hasTickets = await _db.OfficeTickets
            .AnyAsync(t => t.RequestId == requestId, cancellationToken);
        if (hasTickets)
        {
            return;
        }

        var claimIds = await _db.RequestClaims
            .Where(c => c.RequestId == requestId)
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);
        if (claimIds.Count > 0)
        {
            var claimDocuments = await _db.RequestClaimDocuments
                .Where(d => claimIds.Contains(d.ClaimId))
                .ToListAsync(cancellationToken);
            _db.RequestClaimDocuments.RemoveRange(claimDocuments);
        }

        var agentIds = await _db.RequestAgents
            .Where(a => a.RequestId == requestId)
            .Select(a => a.Id)
            .ToListAsync(cancellationToken);
        if (agentIds.Count > 0)
        {
            var agentPlaintiffs = await _db.RequestAgentPlaintiffs
                .Where(p => agentIds.Contains(p.AgentId))
                .ToListAsync(cancellationToken);
            _db.RequestAgentPlaintiffs.RemoveRange(agentPlaintiffs);
        }

        _db.RequestContacts.RemoveRange(await _db.RequestContacts
            .Where(x => x.RequestId == requestId)
            .ToListAsync(cancellationToken));
        _db.RequestAttachments.RemoveRange(await _db.RequestAttachments
            .Where(x => x.RequestId == requestId)
            .ToListAsync(cancellationToken));
        _db.RequestEvents.RemoveRange(await _db.RequestEvents
            .Where(x => x.RequestId == requestId)
            .ToListAsync(cancellationToken));
        _db.RequestParties.RemoveRange(await _db.RequestParties
            .Where(x => x.RequestId == requestId)
            .ToListAsync(cancellationToken));
        _db.RequestAgents.RemoveRange(await _db.RequestAgents
            .Where(x => x.RequestId == requestId)
            .ToListAsync(cancellationToken));
        _db.RequestClaims.RemoveRange(await _db.RequestClaims
            .Where(x => x.RequestId == requestId)
            .ToListAsync(cancellationToken));
        _db.RequestComplaintSubjects.RemoveRange(await _db.RequestComplaintSubjects
            .Where(x => x.RequestId == requestId)
            .ToListAsync(cancellationToken));
        _db.RequestCaseInfos.RemoveRange(await _db.RequestCaseInfos
            .Where(x => x.RequestId == requestId)
            .ToListAsync(cancellationToken));
        _db.RequestSignatures.RemoveRange(await _db.RequestSignatures
            .Where(x => x.RequestId == requestId)
            .ToListAsync(cancellationToken));

        var draft = await _db.Requests
            .FirstOrDefaultAsync(r => r.Id == requestId, cancellationToken);
        if (draft is not null)
        {
            _db.Requests.Remove(draft);
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    private static RequestKind ResolveKind(AdvisorAiResponse analysis)
    {
        var raw = (analysis.Kind ?? analysis.KindLabel ?? string.Empty).Trim();
        var normalized = raw.ToLowerInvariant();
        normalized = normalized
            .Replace("ي", "ی")
            .Replace("ك", "ک")
            .Replace("\u200c", " ")
            .Trim();

        if (Enum.TryParse<RequestKind>(normalized, true, out var parsed) && Enum.IsDefined(parsed))
        {
            return parsed;
        }

        if (normalized.Contains("دادخواست", StringComparison.Ordinal) ||
            normalized.Contains("dadkhast", StringComparison.Ordinal))
        {
            return RequestKind.Dadkhast;
        }

        if (normalized.Contains("اظهارنامه", StringComparison.Ordinal) ||
            normalized.Contains("ekharnameh", StringComparison.Ordinal))
        {
            return RequestKind.Ekharnameh;
        }

        if (normalized.Contains("شکواییه", StringComparison.Ordinal) ||
            normalized.Contains("شکوا", StringComparison.Ordinal) ||
            normalized.Contains("shekvaieh", StringComparison.Ordinal))
        {
            return RequestKind.Shekvaieh;
        }

        if (normalized.Contains("لایحه", StringComparison.Ordinal) ||
            normalized.Contains("layeh", StringComparison.Ordinal))
        {
            return RequestKind.Layeh;
        }

        return RequestKind.Ekharnameh;
    }

    private static SavePartyDto BuildPlaintiffParty(User? user)
    {
        return new SavePartyDto(
            "Plaintiff",
            "NaturalIranian",
            CleanText(user?.FirstName, 100),
            CleanText(user?.LastName, 100),
            null,
            CleanText(user?.NationalCode, 20),
            null,
            null,
            null,
            CleanText(user?.Gender, 20),
            user?.BirthDate,
            CleanText(user?.FatherName, 100),
            CleanText(user?.Job, 100),
            CleanText(user?.Mobile, 20),
            user?.ProvinceId,
            user?.CityId,
            CleanText(user?.Address, 500),
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null);
    }

    private static IEnumerable<SavePartyDto> MapDefendants(AdvisorAiResponse analysis, User? user)
    {
        var fullName = $"{user?.FirstName} {user?.LastName}".Trim();
        var nationalCode = user?.NationalCode?.Trim();

        foreach (var item in (analysis.Defendants ?? []).Take(5))
        {
            var name = CleanText(item.Name, 200);
            if (string.IsNullOrWhiteSpace(name) || string.Equals(name, fullName, StringComparison.Ordinal))
            {
                continue;
            }

            var isLegal = string.Equals(item.Type?.Trim(), "LegalIranian", StringComparison.OrdinalIgnoreCase) ||
                          name.Contains("شرکت", StringComparison.Ordinal) ||
                          name.Contains("بانک", StringComparison.Ordinal) ||
                          name.Contains("مؤسسه", StringComparison.Ordinal) ||
                          name.Contains("موسسه", StringComparison.Ordinal) ||
                          name.Contains("سازمان", StringComparison.Ordinal) ||
                          name.Contains("اداره", StringComparison.Ordinal) ||
                          name.Contains("شهرداری", StringComparison.Ordinal) ||
                          name.Contains("بیمه", StringComparison.Ordinal);

            string? firstName = null;
            string? lastName = null;
            string? companyName = null;

            if (isLegal)
            {
                companyName = name;
            }
            else
            {
                var parts = StripHonorifics(name);
                if (parts.Length == 1)
                {
                    lastName = parts[0];
                }
                else
                {
                    firstName = parts[0];
                    lastName = string.Join(' ', parts.Skip(1));
                }
            }

            var code = CleanText(item.NationalCode, 20);
            if (string.Equals(code, nationalCode, StringComparison.Ordinal))
            {
                code = null;
            }

            yield return new SavePartyDto(
                "Defendant",
                isLegal ? "LegalIranian" : "NaturalIranian",
                firstName,
                lastName,
                companyName,
                isLegal ? null : code,
                isLegal ? code : null,
                null,
                null,
                null,
                null,
                null,
                null,
                CleanText(item.Mobile, 20),
                null,
                null,
                CleanText(item.Address, 500),
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null);
        }
    }

    private static string[] StripHonorifics(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        while (parts.Count > 1)
        {
            var first = parts[0].Trim();
            if (first is "آقای" or "آقا" or "جناب" or "خانم" or "سرکار" or "دکتر" or "مهندس" or "حاج" or "حاجی" or "سید" or "سیده")
            {
                parts.RemoveAt(0);
                continue;
            }

            break;
        }

        return [.. parts];
    }

    private static List<SaveClaimDto> MapClaims(AdvisorAiResponse analysis, string fallbackSubject)
    {
        var claims = new List<SaveClaimDto>();
        var seenDocuments = new HashSet<string>(StringComparer.Ordinal);

        foreach (var item in (analysis.Claims ?? []).Take(10))
        {
            var subject = CleanText(item.Subject, 200);
            if (string.IsNullOrWhiteSpace(subject))
            {
                continue;
            }

            var isFinancial = item.IsFinancial ?? true;
            var isProperty = item.IsProperty ?? false;
            var costType = !isFinancial && !isProperty
                ? "None"
                : !isFinancial && isProperty
                    ? "RealEstate"
                    : "Fixed";

            var documents = (item.Documents ?? [])
                .Select(doc => CleanText(doc, 120))
                .Where(doc => !string.IsNullOrWhiteSpace(doc))
                .Select(doc => doc!)
                .Where(seenDocuments.Add)
                .Take(5)
                .ToList();

            claims.Add(new SaveClaimDto(
                subject,
                CleanText(item.Description, 1000),
                isFinancial,
                isProperty,
                costType,
                isFinancial || isProperty ? item.Amount : null,
                documents));
        }

        if (claims.Count == 0)
        {
            claims.Add(new SaveClaimDto(
                CleanText(fallbackSubject, 200) ?? "خواسته اصلی",
                null,
                true,
                false,
                "Fixed",
                null,
                []));
        }

        return claims;
    }

    private static List<SaveComplaintSubjectDto> MapComplaintSubjects(AdvisorAiResponse analysis, string fallbackSubject)
    {
        var subjects = new List<SaveComplaintSubjectDto>();

        foreach (var item in (analysis.ComplaintSubjects ?? []).Take(10))
        {
            var subject = CleanText(item.Subject, 200);
            if (string.IsNullOrWhiteSpace(subject))
            {
                continue;
            }

            subjects.Add(new SaveComplaintSubjectDto(
                subject,
                null,
                null,
                null,
                CleanText(item.Place, 300),
                item.FinancialLoss));
        }

        if (subjects.Count == 0)
        {
            subjects.Add(new SaveComplaintSubjectDto(
                CleanText(fallbackSubject, 200) ?? "موضوع شکایت",
                null,
                null,
                null,
                null,
                null));
        }

        return subjects;
    }

    private static SaveCaseInfoDto? MapCaseInfo(AdvisorAiResponse analysis, RequestKind kind)
    {
        if (kind is not (RequestKind.Layeh or RequestKind.Dadkhast or RequestKind.Shekvaieh))
        {
            return null;
        }

        var info = analysis.CaseInfo;
        if (info is null)
        {
            return null;
        }

        var caseNumber = CleanText(info.CaseNumber, 100);
        var caseSubRow = CleanText(info.CaseSubRow, 100);
        var archiveNumber = CleanText(info.ArchiveNumber, 100);
        var courtName = CleanText(info.CourtName, 300);

        if (caseNumber is null && archiveNumber is null && courtName is null)
        {
            return null;
        }

        var modeRaw = (info.LookupMode ?? string.Empty).Trim().ToLowerInvariant();
        string? lookupMode;
        if (modeRaw.Contains("archive") || modeRaw.Contains("بایگانی") || (archiveNumber is not null && caseNumber is null))
        {
            lookupMode = "ArchiveNumber";
        }
        else
        {
            lookupMode = "FileNumber";
        }

        string? category = null;
        var categoryRaw = (info.Category ?? string.Empty).Trim().ToLowerInvariant();
        if (categoryRaw.Contains("family") || categoryRaw.Contains("خانواده"))
        {
            category = "Family";
        }
        else if (categoryRaw.Contains("general") || categoryRaw.Contains("حقوقی") || categoryRaw.Contains("civil"))
        {
            category = "GeneralCivil";
        }

        return new SaveCaseInfoDto(
            lookupMode,
            caseNumber,
            caseSubRow,
            archiveNumber,
            category,
            null,
            null,
            courtName,
            null,
            null,
            null);
    }

    private static List<AdvisorRequiredDocumentDto> NormalizeRequiredDocuments(
        AdvisorAiResponse analysis,
        RequestKind kind,
        List<SaveClaimDto>? claims)
    {
        var result = new List<AdvisorRequiredDocumentDto>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var claimDocumentTitles = new HashSet<string>(
            (claims ?? [])
                .SelectMany(c => c.Documents ?? [])
                .Select(title => (title ?? string.Empty).Trim())
                .Where(title => title.Length > 0),
            StringComparer.Ordinal);

        void Add(string? title, string? reason)
        {
            var cleanTitle = CleanText(title, 100);
            if (string.IsNullOrWhiteSpace(cleanTitle) ||
                claimDocumentTitles.Any(t =>
                    t.Contains(cleanTitle, StringComparison.Ordinal) ||
                    cleanTitle.Contains(t, StringComparison.Ordinal)) ||
                !seen.Add(cleanTitle))
            {
                return;
            }

            result.Add(new AdvisorRequiredDocumentDto(cleanTitle, CleanText(reason, 300)));
        }

        foreach (var item in analysis.RequiredDocuments ?? [])
        {
            Add(item.Title, item.Reason);
        }

        if (kind == RequestKind.Layeh)
        {
            Add("رای دادگاه", "برای بررسی و دفاع در پرونده، تصویر یا فایل رأی دادگاه لازم است.");
        }

        if (result.Count == 0)
        {
            switch (kind)
            {
                case RequestKind.Dadkhast:
                    Add("مدارک هویتی", "برای احراز هویت خواهان لازم است.");
                    break;
                case RequestKind.Shekvaieh:
                    Add("مدارک هویتی", "برای احراز هویت شاکی لازم است.");
                    Add("مستندات و دلایل جرم", "هر مدرکی که موضوع شکایت را نشان می‌دهد.");
                    break;
                case RequestKind.Layeh:
                    Add("رای دادگاه", "برای بررسی و دفاع در پرونده لازم است.");
                    break;
                default:
                    Add("مدارک هویتی", "برای احراز هویت اظهارکننده لازم است.");
                    Add("مستندات موضوع اظهارنامه", "قرارداد، چک، رسید یا هر مدرک مرتبط.");
                    break;
            }
        }

        // اگر برای خواسته‌ها مدرکی تعیین نشده، حداقل یک مدرک عمومی مطالبه شود.
        if (kind == RequestKind.Dadkhast && claims is not null && claims.All(c => c.Documents is null || c.Documents.Count == 0))
        {
            Add("مستندات دعوا", "مدرکی که رابطه حقوقی یا موضوع دعوا را نشان می‌دهد.");
        }

        return result.Take(5).ToList();
    }

    private static readonly Regex GeneratedTitlePattern = new(
        @"^(اظهارنامه|دادخواست|شکوائیه|شکوا\u200cییه|لایحه)(\s+(رسمی|بدوی|کیفری|دفاعیه|حقوقی))*\s*[:：]?\s*$",
        RegexOptions.Compiled);

    private static readonly Regex GeneratedAddresseePattern = new(
        @"^(ریاست|رئیس|دادستان|مدیر|شعبه|جناب|سرکار)\s+محترم",
        RegexOptions.Compiled);

    private static readonly Regex GeneratedSalutationPattern = new(
        @"^(با\s+(سلام(\s+و\s+احترام)?|احترام)|سلام\s+علیکم|بسمه\s+تعالی|به\s+نام\s+خدا)\s*[،,.;؛:]?\s*$",
        RegexOptions.Compiled);

    private static readonly Regex GeneratedFieldPattern = new(
        @"^(اظهارکننده|اظهار\s*کننده|مخاطب(\s*\([^)]*\))?|خواهان|خوانده|شاکی|مشتکی\s*[\u200c\s]*عنه|وکیل|نماینده|قیم|سرپرست|طرفین|مشخصات\s+طرفین|نام(\s+و\s+نام\s+خانوادگی|\s+خانوادگی|\s+پدر)?|شغل|کد\s*ملی|شماره(\s+(تماس|تلفن|موبایل|پرونده|بایگانی|سریال|چک|ملی|شناسنامه))?|تلفن|موبایل|نشانی|آدرس|تاریخ|موضوع|شرح(\s+واقعه)?|مرجع\s+قضایی|شعبه|خواسته(\s*ها)?|دلایل(\s+و\s+مستندات)?|مستندات)\s*[:：]",
        RegexOptions.Compiled);

    private static readonly Regex InlineBodyPrefixPattern = new(
        @"^(?:با\s+(?:سلام(?:\s+و\s+احترام)?|احترام)|سلام\s+علیکم|شرح(?:\s+واقعه)?)\s*[:：،,؛;\-–—]*\s*(?<body>.+)$",
        RegexOptions.Compiled);

    private static readonly Regex InlineDroppableFieldPattern = new(
        @"^(?:موضوع|عنوان|شماره(\s+(تماس|تلفن|موبایل|پرونده|بایگانی|سریال|چک))?|کد\s*ملی|نام|اظهارکننده|اظهار\s*کننده|مخاطب(\s*\([^)]*\))?)\s*[:：]",
        RegexOptions.Compiled);

    private static readonly Regex GeneratedFooterPattern = new(
        @"^(?:(?:با\s+تشکر|متشکرم|سپاسگزارم|از\s+توجه\s+شما|والسلام)(?:[،,.\s].*)?|با\s+(?:احترام|تجدید\s+احترام)\s*[.!،]?|(?:اظهارکننده|اظهار\s*کننده|خواهان|شاکی|امضا|مهر|نام(\s+و\s+نام\s+خانوادگی)?)\s*[:：].*)$",
        RegexOptions.Compiled);

    private static string? SanitizeGeneratedContent(string? raw)
    {
        var text = CleanText(raw, 30000);
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var lines = text
            .Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.Length > 0)
            .ToList();

        if (lines.Count == 0)
        {
            return text;
        }

        var start = 0;
        while (start < lines.Count)
        {
            var line = lines[start];
            if (TryExtractInlineBody(line, out var body, out var dropLine))
            {
                if (!dropLine && body.Length > 0)
                {
                    lines[start] = body;
                    break;
                }

                start++;
                continue;
            }

            if (IsGeneratedHeaderLine(line))
            {
                start++;
                continue;
            }

            break;
        }

        var end = lines.Count - 1;
        while (end >= start && GeneratedFooterPattern.IsMatch(lines[end]))
        {
            end--;
        }

        if (end < start)
        {
            return text;
        }

        var cleaned = string.Join("\n", lines.Skip(start).Take(end - start + 1));
        return string.IsNullOrWhiteSpace(cleaned) ? text : cleaned;
    }

    private static bool TryExtractInlineBody(string line, out string body, out bool dropLine)
    {
        body = string.Empty;
        dropLine = false;

        var match = InlineBodyPrefixPattern.Match(line);
        if (match.Success)
        {
            body = match.Groups["body"].Value.Trim();
            return true;
        }

        if (InlineDroppableFieldPattern.IsMatch(line))
        {
            dropLine = true;
            return true;
        }

        return false;
    }

    private static bool IsGeneratedHeaderLine(string line) =>
        GeneratedTitlePattern.IsMatch(line) ||
        GeneratedAddresseePattern.IsMatch(line) ||
        GeneratedSalutationPattern.IsMatch(line) ||
        GeneratedFieldPattern.IsMatch(line);

    private static string? CleanText(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length > maxLength ? trimmed[..maxLength].Trim() : trimmed;
    }

    private static string ToHtml(string? text)
    {
        var normalized = (text ?? string.Empty)
            .Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Trim();

        if (normalized.Length == 0)
        {
            return "<p></p>";
        }

        var builder = new StringBuilder();
        foreach (var line in normalized.Split('\n'))
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }

            builder.Append("<p>").Append(WebUtility.HtmlEncode(trimmed)).Append("</p>");
        }

        return builder.Length == 0 ? "<p></p>" : builder.ToString();
    }
}