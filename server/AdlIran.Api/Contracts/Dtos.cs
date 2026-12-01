using AdlIran.Api.Domain;

namespace AdlIran.Api.Contracts;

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
    string? OfficeName);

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
    DateTime CreatedAt);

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

public static class Labels
{
    public static string Kind(RequestKind kind) => kind switch
    {
        RequestKind.Ekharnameh => "اظهارنامه",
        RequestKind.Dadkhast => "دادخواست",
        RequestKind.Shekvaieh => "شکواییه",
        RequestKind.Layeh => "لایحه",
        _ => kind.ToString()
    };

    public static string KindDescription(RequestKind kind) => kind switch
    {
        RequestKind.Ekharnameh => "سند رسمی برای اعلام، مطالبه، اخطار یا اطلاع‌رسانی یک موضوع حقوقی به شخص حقیقی یا حقوقی دیگر پیش از طرح دعوا در جریان روابط حقوقی. اظهارنامه ابزاری قانونی برای ثبت و ابلاغ درخواست‌ها، تعهدات یا مطالبات به‌صورت مستند و قابل استناد است.",
        RequestKind.Dadkhast => "درخواست رسمی طرح دعوای حقوقی در مراجع قضایی که به‌منظور مطالبه حق، اجرای تعهدات، جبران خسارت یا رسیدگی به اختلافات حقوقی تنظیم می‌شود. دادخواست شامل اطلاعات طرفین دعوا، خواسته، دلایل و مستندات بوده و آغازگر رسیدگی در پرونده‌های حقوقی است.",
        RequestKind.Shekvaieh => "درخواست رسمی برای اعلام وقوع جرم و آغاز رسیدگی کیفری توسط مراجع قضایی یا دادسرا. شکواییه شامل مشخصات شاکی، مشتکی‌عنه، موضوع شکایت، مطلعین و گواهان، شرح واقعه و مستندات مرتبط بوده و مبنای شروع فرآیند تعقیب کیفری منتهی قرار می‌گیرد.",
        RequestKind.Layeh => "متن حقوقی که برای ارائه توضیحات، دفاعیات، پاسخ به ادعاهای طرف مقابل یا تکمیل مستندات پرونده به مرجع قضایی تنظیم و ارسال می‌شود. لایحه به اشخاص کمک می‌کند استدلال‌ها، دلایل و مستندات خود را به‌صورت مکتوب و رسمی در روند رسیدگی مطرح کنند.",
        _ => string.Empty
    };

    public static string Status(RequestStatus status) => status switch
    {
        RequestStatus.Draft => "در حال تکمیل",
        RequestStatus.AwaitingPayment => "در انتظار پرداخت",
        RequestStatus.AwaitingOffice => "در انتظار پذیرش دفتر",
        RequestStatus.AcceptedByOffice => "پذیرفته شده توسط دفتر",
        RequestStatus.NeedsRevision => "نیازمند ویرایش",
        RequestStatus.Revised => "ویرایش شده",
        RequestStatus.PaymentConfirmed => "پرداخت تأییدشده",
        RequestStatus.AwaitingSignature => "در انتظار امضا",
        RequestStatus.Completed => "تکمیل شده",
        RequestStatus.Rejected => "رد شده",
        RequestStatus.Archived => "آرشیو",
        _ => status.ToString()
    };

    public static string TicketStatusLabel(TicketStatus status) => status switch
    {
        TicketStatus.Open => "در انتظار بررسی",
        TicketStatus.InProgress => "در حال بررسی",
        TicketStatus.Answered => "پاسخ داده شده",
        TicketStatus.Closed => "بسته شده",
        _ => status.ToString()
    };

    public static string TicketAuthorLabel(TicketAuthor author) => author switch
    {
        TicketAuthor.Citizen => "درخواست‌دهنده",
        TicketAuthor.Office => "دفتر قضایی",
        TicketAuthor.System => "سامانه",
        _ => author.ToString()
    };

    public static readonly string[] TicketCategories =
    {
        "اصلاح اطلاعات درخواست",
        "تکمیل مدارک و مستندات",
        "هماهنگی تماس و امضای الکترونیکی",
        "عدم امکان برقراری تماس با مشتری",
        "تکمیل پرداخت",
        "اعلام علت عدم امکان ادامه رسیدگی"
    };

    public static string Applicant(ApplicantType type) => type switch
    {
        ApplicantType.Self => "خود شخص",
        ApplicantType.Lawyer => "وکیل",
        ApplicantType.Representative => "نماینده",
        _ => type.ToString()
    };

    public static string ContactKindLabel(ContactKind kind) => kind switch
    {
        Domain.ContactKind.IranianNatural => "شخص حقیقی ایرانی",
        Domain.ContactKind.ForeignNatural => "شخص حقیقی خارجی",
        Domain.ContactKind.IranianLegal => "شخص حقوقی ایرانی",
        _ => kind.ToString()
    };

    public static string StepTitle(RequestStatus status) => status switch
    {
        RequestStatus.Draft => "تکمیل اطلاعات درخواست",
        RequestStatus.AwaitingPayment => "پرداخت هزینه خدمات",
        RequestStatus.AwaitingOffice => "در انتظار پذیرش دفتر",
        RequestStatus.AcceptedByOffice => "در حال بررسی در دفتر قضایی",
        RequestStatus.NeedsRevision => "نیازمند اصلاح اطلاعات",
        RequestStatus.Revised => "بازبینی پس از ویرایش",
        RequestStatus.PaymentConfirmed => "پرداخت تأییدشده",
        RequestStatus.AwaitingSignature => "آماده امضای الکترونیکی",
        RequestStatus.Completed => "سند شما صادر شد",
        RequestStatus.Rejected => "درخواست رد شده است",
        RequestStatus.Archived => "درخواست آرشیو شده است",
        _ => string.Empty
    };

    public static string StepDescription(RequestStatus status) => status switch
    {
        RequestStatus.Draft => "اطلاعات درخواست را تکمیل و ارسال کنید.",
        RequestStatus.AwaitingPayment => "برای ادامه فرآیند، هزینه خدمات را پرداخت کنید.",
        RequestStatus.AwaitingOffice => "درخواست شما در استخر درخواست‌های باز دفاتر قضایی قرار دارد.",
        RequestStatus.AcceptedByOffice => "درخواست شما توسط دفتر قضایی پذیرفته شده و در حال بررسی است.",
        RequestStatus.NeedsRevision => "موارد اعلام‌شده توسط دفتر را اصلاح و درخواست را ارسال مجدد کنید.",
        RequestStatus.Revised => "ویرایش‌های شما ثبت شد و در انتظار بازبینی مجدد دفتر است.",
        RequestStatus.PaymentConfirmed => "پرداخت شما تأیید شده و درخواست در حال تکمیل است.",
        RequestStatus.AwaitingSignature => "بررسی دفتر انجام شد؛ سند آماده امضای شماست.",
        RequestStatus.Completed => "سند نهایی در بخش درخواست‌های من قابل دانلود است.",
        RequestStatus.Rejected => "توضیحات دفتر را مطالعه کنید و در صورت نیاز درخواست جدید ثبت کنید.",
        RequestStatus.Archived => "این درخواست در آرشیو دفتر قضایی قرار گرفته است.",
        _ => string.Empty
    };

    public static int Progress(RequestStatus status) => status switch
    {
        RequestStatus.Draft => 20,
        RequestStatus.AwaitingPayment => 40,
        RequestStatus.AwaitingOffice => 30,
        RequestStatus.AcceptedByOffice => 50,
        RequestStatus.NeedsRevision => 45,
        RequestStatus.Revised => 55,
        RequestStatus.PaymentConfirmed => 70,
        RequestStatus.AwaitingSignature => 80,
        RequestStatus.Completed => 100,
        RequestStatus.Rejected => 45,
        RequestStatus.Archived => 100,
        _ => 0
    };

    public static int CurrentStep(RequestStatus status) => status switch
    {
        RequestStatus.Draft => 1,
        RequestStatus.AwaitingOffice => 2,
        RequestStatus.AcceptedByOffice => 2,
        RequestStatus.NeedsRevision => 2,
        RequestStatus.Revised => 2,
        RequestStatus.AwaitingPayment => 3,
        RequestStatus.PaymentConfirmed => 3,
        RequestStatus.AwaitingSignature => 4,
        RequestStatus.Completed => 5,
        RequestStatus.Rejected => 2,
        RequestStatus.Archived => 5,
        _ => 1
    };
}
