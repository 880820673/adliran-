using AdlIran.Domain;

namespace AdlIran.Application.Contracts;

public record CityDto(int Id, string Name);

public record ProvinceDto(int Id, string Name, List<CityDto> Cities);

public record SubjectDto(int Id, string Title);

public record LookupDto(
    List<ProvinceDto> Provinces,
    List<SubjectDto> Subjects,
    List<OptionDto> RequestKinds,
    List<OptionDto> ApplicantTypes,
    List<OptionDto> ContactKinds,
    List<OptionDto> Genders,
    List<ClaimSubjectDto> ClaimSubjects);

public record OptionDto(string Value, string Label);

public record ClaimSubjectDto(
    Guid Id,
    string Title,
    bool IsFinancial,
    bool IsProperty,
    bool IsActive,
    int SortOrder,
    List<string> Kinds,
    List<string> Documents);

public record SaveClaimSubjectDto(
    string Title,
    bool IsFinancial,
    bool IsProperty,
    bool IsActive,
    List<string>? Documents,
    List<string>? Kinds);

public record UserDto(
    Guid Id,
    string Mobile,
    string FirstName,
    string LastName,
    string FullName,
    string? NationalCode,
    string? FatherName,
    string? Job,
    string? Gender,
    DateTime? BirthDate,
    string? Address,
    string? PostalCode,
    int? ProvinceId,
    string? ProvinceName,
    int? CityId,
    string? CityName,
    bool IsProfileComplete,
    string Role,
    string RoleLabel,
    string IdentityStatus,
    string IdentityStatusLabel);

public record RequestCodeResultDto(
    string Mobile,
    bool Exists,
    string DevCode,
    int ExpiresIn,
    string Message,
    string Channel = "demo");

public record AuthResultDto(string Token, UserDto User, bool RequiresProfile);

public record ContactDto(
    Guid Id,
    string Kind,
    string KindLabel,
    string DisplayName,
    string? FirstName,
    string? LastName,
    string? CompanyName,
    string? NationalCode,
    string? FidaCode,
    string? RegistrationNumber,
    DateTime? RegistrationDate,
    string? Gender,
    DateTime? BirthDate,
    string? FatherName,
    string? Job,
    string? Mobile,
    int? ProvinceId,
    string? ProvinceName,
    int? CityId,
    string? CityName,
    string? Address,
    DateTime CreatedAt);

public record AttachmentDto(Guid Id, string FileName, long Size, string Url, string ContentType, DateTime CreatedAt, string? Title);

public record UpdateAttachmentTitleDto(string? Title);

public record RequestEventDto(Guid Id, string Title, string? Description, string? Actor, DateTime CreatedAt);

public record RequestSummaryDto(
    Guid Id,
    string TrackingCode,
    string Kind,
    string KindLabel,
    string Status,
    string StatusLabel,
    int CurrentStep,
    string StepTitle,
    string StepDescription,
    int Progress,
    string? Subject,
    string? ContentPreview,
    long Amount,
    bool IsPaid,
    DateTime? SubmittedAt,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    int ContactsCount,
    int AttachmentsCount,
    string CitizenName,
    string? ApplicantType,
    string? ApplicantTypeLabel,
    DateTime? DueAt,
    string? OfficeName,
    int TicketCount,
    bool IsUrgent = false);

public record RequestDetailDto(
    Guid Id,
    string TrackingCode,
    string Kind,
    string KindLabel,
    string? KindDescription,
    string Status,
    string StatusLabel,
    int CurrentStep,
    int Progress,
    string? Subject,
    string? Content,
    long Amount,
    bool IsPaid,
    long? CourtFee,
    string? CourtFeePaymentCode,
    string ApplicantType,
    string ApplicantTypeLabel,
    string? OfficeCode,
    string? PowerOfAttorneyUrl,
    string? RepresentativeDocUrl,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? PaidAt,
    DateTime? SubmittedAt,
    DateTime? SignedAt,
    string? ReviewNote,
    UserDto Citizen,
    List<ContactDto> Contacts,
    List<AttachmentDto> Attachments,
    List<RequestEventDto> Events,
    DateTime? DueAt,
    DateTime? AcceptedAt,
    string? RevisionNote,
    bool IsClaimed,
    string? OfficeName,
    List<CitizenTicketDto> Tickets,
    RequestCaseInfoDto? CaseInfo,
    List<RequestPartyDto> Parties,
    List<RequestAgentDto> Agents,
    List<RequestClaimDto> Claims,
    List<RequestComplaintSubjectDto> ComplaintSubjects,
    string? OtherDocuments,
    bool ExpertOpinionRequested,
    List<RequestSignatureDto> Signatures,
    string? FinalDocumentUrl,
    string? FinalDocumentName,
    string? FinalDocumentCode,
    Guid? TargetOfficeId = null,
    string? TargetOfficeName = null,
    string? DispatchMode = null,
    string? SakhaTrackingCode = null,
    string? DraftDocumentUrl = null,
    string? DraftDocumentName = null,
    DateTime? DraftApprovedAt = null,
    string? SignatureCode = null,
    DateTime? SignatureCodeSubmittedAt = null,
    bool IsUrgent = false,
    string? ReturnedFromOfficeName = null,
    List<string>? RequiredDocuments = null,
    string? PaymentMethod = null);

/// <summary>دفتر قضایی فعال برای انتخاب هنگام ارسال درخواست.</summary>
public record OfficeOptionDto(
    Guid Id,
    string Name,
    string? ProvinceName,
    string? CityName,
    string? Mobile,
    string? OfficeCode = null);

/// <summary>روش ارسال درخواست به دفاتر قضایی هنگام پرداخت.</summary>
public record PayRequestDto(
    string? DispatchMode = null,
    Guid? OfficeId = null,
    bool IsUrgent = false,
    string? PaymentMethod = null);

public record WalletTransactionDto(
    Guid Id,
    long Amount,
    long BalanceAfter,
    string Type,
    string TypeLabel,
    string Title,
    Guid? ReferenceId,
    DateTime CreatedAt);

public record WalletDto(long Balance, List<WalletTransactionDto> Transactions);

public record WalletTopUpRequest(long Amount);

public record RequestSignatureDto(
    Guid Id,
    Guid? PartyId,
    Guid? AgentId,
    string SignerName,
    string SignerRole,
    string SignerRoleLabel,
    string? RepresentedNames,
    int SortOrder,
    bool IsSigned,
    string? Code,
    DateTime? SignedAt);

public record CitizenTicketDto(
    Guid Id,
    string Code,
    string Category,
    string Subject,
    string Description,
    string Status,
    string StatusLabel,
    string? CloseReason,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? ClosedAt,
    DateTime? DueAt,
    string OfficeName,
    bool HasNewOfficeReply,
    List<TicketMessageDto> Messages);

public record DashboardDto(
    UserDto User,
    RequestSummaryDto? ActiveRequest,
    List<RequestSummaryDto> Requests,
    List<ContactDto> RecentContacts,
    int TotalRequests,
    int CompletedRequests,
    int OpenRequests,
    long WalletBalance);

public record CreateRequestDto(RequestKind Kind, ApplicantType ApplicantType, string? OfficeCode, string? PowerOfAttorneyUrl, string? RepresentativeDocUrl, string? OtherDocuments = null, bool ExpertOpinionRequested = false);

public record SaveContactsDto(List<Guid> ContactIds);

public record SaveContentDto(string Subject, string Content, List<Guid> AttachmentIds);

/// <summary>ذخیرهٔ فیلدهای مرحلهٔ اول (سایر مستندات و درخواست نظریه کارشناس).</summary>
public record SaveDocumentsDto(string? OtherDocuments, bool ExpertOpinionRequested);

/// <summary>ذخیرهٔ فهرست خواسته‌ها بدون تغییر سایر بخش‌های پرونده.</summary>
public record SaveClaimsDto(List<SaveClaimDto> Claims);

// ————— داده‌های ساختاری هر خدمت (لایحه، دادخواست، شکوائیه) —————

public record RequestPartyDto(
    Guid Id,
    string Role,
    string RoleLabel,
    string Type,
    string TypeLabel,
    string DisplayName,
    string? FirstName,
    string? LastName,
    string? CompanyName,
    string? NationalCode,
    string? LegalId,
    string? RegistrationNumber,
    DateTime? RegistrationDate,
    string? Gender,
    DateTime? BirthDate,
    string? FatherName,
    string? Job,
    string? Mobile,
    int? ProvinceId,
    string? ProvinceName,
    int? CityId,
    string? CityName,
    string? Address,
    string? RepFirstName,
    string? RepLastName,
    string? RepNationalCode,
    string? RepGender,
    DateTime? RepBirthDate,
    string? RepFatherName,
    string? RepMobile,
    string? RepAddress);

public record RequestAgentDto(
    Guid Id,
    string Role,
    string RoleLabel,
    string DisplayName,
    string? FirstName,
    string? LastName,
    string? Job,
    string? NationalCode,
    string? Mobile,
    string? LicenseNumber,
    string? Relation,
    bool ForAllPlaintiffs,
    List<string> PlaintiffNationalCodes,
    DateTime CreatedAt);

public record RequestClaimDto(
    Guid Id,
    string Subject,
    string? Description,
    bool IsFinancial,
    bool IsProperty,
    string CostType,
    string CostTypeLabel,
    long? Amount,
    List<string> Documents);

public record RequestComplaintSubjectDto(
    Guid Id,
    string Subject,
    DateTime? CrimeDate,
    int? ProvinceId,
    string? ProvinceName,
    int? CityId,
    string? CityName,
    string? Place,
    long? FinancialLoss);

public record RequestCaseInfoDto(
    string? LookupMode,
    string? LookupModeLabel,
    string? CaseNumber,
    string? CaseSubRow,
    string? ArchiveNumber,
    string? Category,
    string? CategoryLabel,
    int? ProvinceId,
    string? ProvinceName,
    int? CityId,
    string? CityName,
    string? CourtName,
    int? PoliceProvinceId,
    string? PoliceProvinceName,
    int? PoliceCityId,
    string? PoliceCityName,
    string? PoliceStation);

public record SaveCaseInfoDto(
    string? LookupMode,
    string? CaseNumber,
    string? CaseSubRow,
    string? ArchiveNumber,
    string? Category,
    int? ProvinceId,
    int? CityId,
    string? CourtName,
    int? PoliceProvinceId,
    int? PoliceCityId,
    string? PoliceStation);

public record SavePartyDto(
    string Role,
    string Type,
    string? FirstName,
    string? LastName,
    string? CompanyName,
    string? NationalCode,
    string? LegalId,
    string? RegistrationNumber,
    DateTime? RegistrationDate,
    string? Gender,
    DateTime? BirthDate,
    string? FatherName,
    string? Job,
    string? Mobile,
    int? ProvinceId,
    int? CityId,
    string? Address,
    string? RepFirstName,
    string? RepLastName,
    string? RepNationalCode,
    string? RepGender,
    DateTime? RepBirthDate,
    string? RepFatherName,
    string? RepMobile,
    string? RepAddress);

public record SaveClaimDto(
    string Subject,
    string? Description,
    bool IsFinancial,
    bool IsProperty,
    string CostType,
    long? Amount,
    List<string>? Documents);

public record SaveComplaintSubjectDto(
    string Subject,
    DateTime? CrimeDate,
    int? ProvinceId,
    int? CityId,
    string? Place,
    long? FinancialLoss);

public record SaveRequestAgentDto(
    string Role,
    string? FirstName,
    string? LastName,
    string? Job,
    string? NationalCode,
    string? Mobile,
    string? LicenseNumber,
    string? Relation,
    bool ForAllPlaintiffs,
    List<string>? PlaintiffNationalCodes);

/// <summary>
/// ذخیرهٔ گام‌های اختصاصی هر خدمت. هر بخشی که null باشد تغییر نمی‌کند.
/// </summary>
public record SaveRequestDetailsDto(
    SaveCaseInfoDto? CaseInfo,
    List<SavePartyDto>? Parties,
    List<SaveRequestAgentDto>? Agents,
    List<SaveClaimDto>? Claims,
    List<SaveComplaintSubjectDto>? ComplaintSubjects);

public record SaveContactDto(
    ContactKind Kind,
    string? FirstName,
    string? LastName,
    string? CompanyName,
    string? NationalCode,
    string? FidaCode,
    string? RegistrationNumber,
    DateTime? RegistrationDate,
    string? Gender,
    DateTime? BirthDate,
    string? FatherName,
    string? Job,
    string? Mobile,
    int? ProvinceId,
    int? CityId,
    string? Address);

public record ReviewDto(
    bool Approve,
    string? Note,
    string? SakhaTrackingCode = null,
    string? CourtFeePaymentCode = null,
    string? DraftDocumentUrl = null,
    string? DraftDocumentName = null,
    Guid? DraftAttachmentId = null);

public record RevisionDto(string Note);

public record RejectDto(string? Note);

public record TicketMessageDto(
    Guid Id,
    string Author,
    string AuthorLabel,
    string AuthorName,
    string Body,
    DateTime CreatedAt,
    List<AttachmentDto> Attachments);

public record OfficeTicketSummaryDto(
    Guid Id,
    string Code,
    Guid RequestId,
    string RequestTrackingCode,
    string RequestKind,
    string? RequestSubject,
    string CitizenName,
    string? CitizenMobile,
    string Category,
    string Subject,
    string Status,
    string StatusLabel,
    string? CloseReason,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? ClosedAt,
    DateTime? DueAt,
    string OperatorName,
    int MessagesCount,
    string? LastAuthor,
    bool HasNewCitizenMessage);

public record CitizenTicketAlertDto(
    Guid RequestId,
    string RequestTrackingCode,
    string KindLabel,
    int Step,
    Guid TicketId,
    string TicketCode,
    string Subject,
    string Category,
    string LastMessage,
    DateTime UpdatedAt);

public record CitizenTicketAlertsDto(
    int Count,
    List<CitizenTicketAlertDto> Items);

public record OfficeTicketDetailDto(
    Guid Id,
    string Code,
    Guid RequestId,
    string RequestTrackingCode,
    string RequestKind,
    string? RequestSubject,
    string CitizenName,
    string? CitizenMobile,
    string Category,
    string Subject,
    string Description,
    string Status,
    string StatusLabel,
    string? CloseReason,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? ClosedAt,
    DateTime? DueAt,
    string OperatorName,
    List<TicketMessageDto> Messages);

public record OfficeSummaryDto(
    string OfficeName,
    string OfficeCode,
    int PoolCount,
    int MyCount,
    int CompletedCount,
    int TicketsCount,
    int IncomingMessages,
    int NewTickets,
    int DueSoonCount,
    double Score,
    int Rank,
    string Level,
    string LevelHint);

public record OfficeReportDto(
    int Total,
    int Accepted,
    int Completed,
    int NeedsRevision,
    double AverageResponseHours,
    List<CountPointDto> ByKind,
    List<CountPointDto> ByStatus,
    List<CountPointDto> Monthly);

public record CountPointDto(string Label, int Value);

public record OfficePerformanceDto(
    double Score,
    int Rank,
    string Level,
    List<PerformanceMetricDto> Metrics,
    List<CountPointDto> Weekly);

public record PerformanceMetricDto(string Label, string Value, string Hint, int Percent);

public record OfficeAccountDto(
    string OfficeName,
    string OfficeCode,
    string ManagerName,
    string Mobile,
    string? NationalCode,
    string? ProvinceName,
    string? CityName,
    string? Address,
    string JoinedAt,
    string Phone,
    string Email);

public record CreateTicketDto(Guid RequestId, string Category, string Subject, string Description);

public record CreateCitizenTicketDto(
    string Category,
    string Subject,
    string Description,
    string? PaymentCode = null,
    List<Guid>? AttachmentIds = null);

public record CourtFeePaymentCodeDto(string? Code);

public record TicketMessageInputDto(string Body);

public record ConfirmSignatureDto(
    string? Code,
    Guid? SignatureId = null,
    string? FinalDocumentUrl = null,
    string? FinalDocumentName = null,
    string? FinalDocumentCode = null,
    Guid? FinalDocumentAttachmentId = null);

public record SubmitSignatureCodeDto(string? Code);

public record CitizenTicketMessageDto(string? Body, List<Guid>? AttachmentIds);

public record CloseTicketDto(string? Reason);

public record ProfileDto(
    string FirstName,
    string LastName,
    string? NationalCode,
    string? FatherName,
    string? Job,
    string? Gender,
    DateTime? BirthDate,
    string? Address,
    string? PostalCode,
    int? ProvinceId,
    int? CityId);

public record AdvisorMessageDto(string Role, string Content);

public record AdvisorChatRequest(List<AdvisorMessageDto>? Messages);

public record AdvisorChatResponse(string Reply, AdvisorTokenUsageDto? TokenUsage = null);

public record AdvisorSessionDto(
    Guid Id,
    long FeeAmount,
    bool IsPaid,
    DateTime? PaidAt,
    bool IsAnalyzed,
    Guid? RequestId,
    string? RequestTrackingCode,
    string? Kind,
    string? KindLabel,
    string? Summary,
    string? Description,
    List<AttachmentDto> Attachments,
    DateTime CreatedAt,
    DateTime? AnalyzedAt,
    List<AdvisorMessageDto>? Messages = null,
    string? PaymentMethod = null);

public record AdvisorDraftRequest(string? Description, List<Guid>? AttachmentIds);

public record AdvisorPayRequest(string? PaymentMethod = null);

public record AdvisorSessionSummaryDto(
    Guid Id,
    string? Kind,
    string? KindLabel,
    string? Summary,
    Guid? RequestId,
    string? RequestTrackingCode,
    bool IsAnalyzed,
    DateTime CreatedAt,
    DateTime? AnalyzedAt);

public record AdvisorAnalyzeRequest(Guid SessionId, string? Description, List<Guid>? AttachmentIds);

public record AdvisorIntakeChatRequest(string? Message, List<Guid>? AttachmentIds, bool ForceAnalyze = false);

public record AdvisorTokenUsageDto(int PromptTokens, int CompletionTokens, int TotalTokens);

public record AdvisorIntakeChatResponse(
    string Reply,
    bool Ready,
    AdvisorAnalysisResultDto? Result,
    List<AttachmentDto>? Attachments = null,
    AdvisorTokenUsageDto? TokenUsage = null);

public record AdvisorRequiredDocumentDto(string Title, string? Reason);

public record AdvisorAnalysisResultDto(
    Guid SessionId,
    Guid RequestId,
    string TrackingCode,
    string Kind,
    string KindLabel,
    string Subject,
    string Summary,
    string? Reason,
    List<AdvisorRequiredDocumentDto> RequiredDocuments,
    List<string> MissingInfo,
    AdvisorTokenUsageDto? TokenUsage = null);

public record AdvisorStateDto(
    long FeeAmount,
    AdvisorSessionDto? ActiveSession,
    AdvisorAnalysisResultDto? LastResult,
    List<AdvisorSessionSummaryDto>? History = null,
    long WalletBalance = 0);
