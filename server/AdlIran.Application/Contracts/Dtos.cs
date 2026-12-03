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
    List<OptionDto> Genders);

public record OptionDto(string Value, string Label);

public record UserDto(
    Guid Id,
    string Mobile,
    string FirstName,
    string LastName,
    string FullName,
    string? NationalCode,
    string? FatherName,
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
    string RoleLabel);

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
    string? Mobile,
    int? ProvinceId,
    string? ProvinceName,
    int? CityId,
    string? CityName,
    string? Address,
    DateTime CreatedAt);

public record AttachmentDto(Guid Id, string FileName, long Size, string Url, string ContentType, DateTime CreatedAt);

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
    int TicketCount);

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
    long CourtFee,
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
    List<CitizenTicketDto> Tickets);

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

public record CreateRequestDto(RequestKind Kind, ApplicantType ApplicantType, string? OfficeCode, string? PowerOfAttorneyUrl, string? RepresentativeDocUrl);

public record SaveContactsDto(List<Guid> ContactIds);

public record SaveContentDto(string Subject, string Content, List<Guid> AttachmentIds);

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
    string? Mobile,
    int? ProvinceId,
    int? CityId,
    string? Address);

public record ReviewDto(bool Approve, string? Note);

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
    int MessagesCount);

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

public record TicketMessageInputDto(string Body);

public record CitizenTicketMessageDto(string? Body, List<Guid>? AttachmentIds);

public record CloseTicketDto(string? Reason);

public record ProfileDto(
    string FirstName,
    string LastName,
    string? NationalCode,
    string? FatherName,
    string? Gender,
    DateTime? BirthDate,
    string? Address,
    string? PostalCode,
    int? ProvinceId,
    int? CityId);
