using AdlIran.Application.Contracts;
using AdlIran.Domain;

namespace AdlIran.Application.Services;

/// <summary>ساختار خروجی JSON مدل هوش مصنوعی برای تحلیل موضوع و تنظیم پیش‌نویس.</summary>
internal sealed class AdvisorAiResponse
{
    public string? Kind { get; set; }
    public string? KindLabel { get; set; }
    public string? Reason { get; set; }
    public string? Subject { get; set; }
    public string? Content { get; set; }
    public string? Summary { get; set; }
    public List<AdvisorAiParty>? Defendants { get; set; }
    public List<AdvisorAiClaim>? Claims { get; set; }
    public List<AdvisorAiComplaintSubject>? ComplaintSubjects { get; set; }
    public AdvisorAiCaseInfo? CaseInfo { get; set; }
    public List<AdvisorAiRequiredDoc>? RequiredDocuments { get; set; }
    public List<string>? MissingInfo { get; set; }
}

internal sealed class AdvisorAiParty
{
    public string? Name { get; set; }
    public string? Type { get; set; }
    public string? NationalCode { get; set; }
    public string? Mobile { get; set; }
    public string? Address { get; set; }
}

internal sealed class AdvisorAiClaim
{
    public string? Subject { get; set; }
    public string? Description { get; set; }
    public bool? IsFinancial { get; set; }
    public bool? IsProperty { get; set; }
    public long? Amount { get; set; }
    public List<string>? Documents { get; set; }
}

internal sealed class AdvisorAiComplaintSubject
{
    public string? Subject { get; set; }
    public string? Place { get; set; }
    public long? FinancialLoss { get; set; }
    public string? CrimeDate { get; set; }
}

internal sealed class AdvisorAiCaseInfo
{
    public string? LookupMode { get; set; }
    public string? CaseNumber { get; set; }
    public string? CaseSubRow { get; set; }
    public string? ArchiveNumber { get; set; }
    public string? Category { get; set; }
    public string? CourtName { get; set; }
}

internal sealed class AdvisorAiRequiredDoc
{
    public string? Title { get; set; }
    public string? Reason { get; set; }
}

internal sealed class AdvisorIntakeReply
{
    public string? Reply { get; set; }
    public bool Ready { get; set; }
}

internal sealed class AdvisorDraftOutcome
{
    public Guid RequestId { get; init; }
    public string TrackingCode { get; init; } = string.Empty;
    public RequestKind Kind { get; init; }
    public string Subject { get; init; } = string.Empty;
    public string Summary { get; init; } = string.Empty;
    public string? Reason { get; init; }
    public List<AdvisorRequiredDocumentDto> RequiredDocuments { get; init; } = [];
    public List<string> MissingInfo { get; init; } = [];
}