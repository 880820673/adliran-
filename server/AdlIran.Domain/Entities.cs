namespace AdlIran.Domain;

public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Mobile { get; set; } = string.Empty;
    public string? PasswordHash { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? NationalCode { get; set; }
    public string? FatherName { get; set; }
    public string? Job { get; set; }
    public string? Gender { get; set; }
    public DateTime? BirthDate { get; set; }
    public string? Address { get; set; }
    public string? PostalCode { get; set; }
    public int? ProvinceId { get; set; }
    public int? CityId { get; set; }
    public bool IsProfileComplete { get; set; }
    public IdentityStatus IdentityStatus { get; set; } = IdentityStatus.Unverified;
    public DateTime? IdentityVerifiedAt { get; set; }
    public UserRole Role { get; set; } = UserRole.Citizen;
    public string? BaleChatId { get; set; }
    public DateTime? BaleLinkedAt { get; set; }
    /// <summary>کد چهاررقمی دفتر قضایی؛ فقط برای مدیران دفتر مقدار دارد.</summary>
    public string? OfficeCode { get; set; }
    /// <summary>موجودی حساب کیف پول (تومان).</summary>
    public long WalletBalance { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Province? Province { get; set; }
    public City? City { get; set; }
}

/// <summary>
/// درخواست تأیید هویت با کارت ملی و تصویر چهرهٔ زنده.
/// تصاویر در فضای خصوصی (خارج از wwwroot) نگهداری می‌شوند.
/// </summary>
public class IdentityVerification
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public IdentityStatus Status { get; set; } = IdentityStatus.Pending;
    /// <summary>امتیاز شباهت چهره (۰ تا ۱) که در مرورگر محاسبه شده است.</summary>
    public double? Score { get; set; }
    public string? CardImage { get; set; }
    public string? SelfieImage { get; set; }
    /// <summary>خلاصهٔ چالش زنده‌بودن (چرخش سر) به‌صورت JSON.</summary>
    public string? LivenessData { get; set; }
    public string? Note { get; set; }
    public Guid? ReviewedBy { get; set; }
    public string? ReviewerName { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public User? User { get; set; }
}

public class Province
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public List<City> Cities { get; set; } = new();
}

public class City
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int ProvinceId { get; set; }
    public Province? Province { get; set; }
}

public class Contact
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public ContactKind Kind { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? CompanyName { get; set; }
    public string? NationalCode { get; set; }
    public string? FidaCode { get; set; }
    public string? RegistrationNumber { get; set; }
    public DateTime? RegistrationDate { get; set; }
    public string? Gender { get; set; }
    public DateTime? BirthDate { get; set; }
    public string? FatherName { get; set; }
    public string? Job { get; set; }
    public string? Mobile { get; set; }
    public int? ProvinceId { get; set; }
    public int? CityId { get; set; }
    public string? Address { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public User? User { get; set; }
    public Province? Province { get; set; }
    public City? City { get; set; }
}

public class Request
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string TrackingCode { get; set; } = string.Empty;
    public Guid UserId { get; set; }
    public RequestKind Kind { get; set; }
    public ApplicantType ApplicantType { get; set; } = ApplicantType.Self;
    public string? OfficeCode { get; set; }
    public string? PowerOfAttorneyUrl { get; set; }
    public string? RepresentativeDocUrl { get; set; }
    public string? Subject { get; set; }
    public string? Content { get; set; }
    public string? OtherDocuments { get; set; }
    public bool ExpertOpinionRequested { get; set; }
    public RequestStatus Status { get; set; } = RequestStatus.Draft;
    public int CurrentStep { get; set; } = 1;
    public long Amount { get; set; }
    public bool IsPaid { get; set; }
    /// <summary>روش پرداخت هزینه خدمات: Wallet (کیف پول) یا Direct (پرداخت مستقیم).</summary>
    public string? PaymentMethod { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? PaidAt { get; set; }
    /// <summary>شناسه پرداخت هزینه دادرسی در سامانه آپ؛ توسط مدیر دفتر ثبت می‌شود.</summary>
    public string? CourtFeePaymentCode { get; set; }
    /// <summary>کد رهگیری ثبت اطلاعات در سامانه سخا که مدیر دفتر هنگام بررسی وارد می‌کند.</summary>
    public string? SakhaTrackingCode { get; set; }
    /// <summary>نشانی فایل پیش‌نویس آماده‌شده در سخا.</summary>
    public string? DraftDocumentUrl { get; set; }
    /// <summary>نام فایل پیش‌نویس آماده‌شده در سخا.</summary>
    public string? DraftDocumentName { get; set; }
    /// <summary>زمان تأیید پیش‌نویس توسط شهروند پیش از پرداخت هزینه دادرسی.</summary>
    public DateTime? DraftApprovedAt { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? ReviewNote { get; set; }
    public DateTime? SignedAt { get; set; }
    /// <summary>کد پیامکی امضا که شهروند برای ثبت در سخا اعلام می‌کند.</summary>
    public string? SignatureCode { get; set; }
    /// <summary>زمان اعلام کد پیامکی امضا توسط شهروند.</summary>
    public DateTime? SignatureCodeSubmittedAt { get; set; }
    /// <summary>نشانی فایل سند قضایی نهایی که مدیر دفتر بارگذاری می‌کند.</summary>
    public string? FinalDocumentUrl { get; set; }
    public string? FinalDocumentName { get; set; }
    /// <summary>کد رهگیری سند قضایی صادرشده که مدیر دفتر ثبت می‌کند.</summary>
    public string? FinalDocumentCode { get; set; }
    public DateTime? FinalDocumentUploadedAt { get; set; }
    public Guid? OfficeId { get; set; }
    /// <summary>دفتری که شهروند برای ارسال انتخاب کرده است (حالت انتخاب از فهرست یا QR).</summary>
    public Guid? TargetOfficeId { get; set; }
    /// <summary>روش ارسال به دفاتر: Auto (خودکار)، List (فهرست) یا Qr.</summary>
    public string? DispatchMode { get; set; }
    /// <summary>درخواست فوری با مهلت کوتاه‌تر برای دفتر قضایی.</summary>
    public bool IsUrgent { get; set; }
    /// <summary>نام دفتری که درخواست به دلیل پایان مهلت از آن به استخر عمومی بازگشت.</summary>
    public string? ReturnedFromOfficeName { get; set; }
    /// <summary>فهرست JSON عنوان مدارک اجباری که مشاور هوشمند برای این درخواست تعیین کرده است.</summary>
    public string? RequiredDocumentsJson { get; set; }
    public DateTime? AcceptedAt { get; set; }
    public DateTime? DueAt { get; set; }
    public string? RevisionNote { get; set; }

    public User? User { get; set; }
    public User? Office { get; set; }
    public User? TargetOffice { get; set; }
    public RequestCaseInfo? CaseInfo { get; set; }
    public List<RequestContact> RequestContacts { get; set; } = new();
    public List<RequestAttachment> Attachments { get; set; } = new();
    public List<RequestEvent> Events { get; set; } = new();
    public List<OfficeTicket> Tickets { get; set; } = new();
    public List<RequestParty> Parties { get; set; } = new();
    public List<RequestAgent> Agents { get; set; } = new();
    public List<RequestClaim> Claims { get; set; } = new();
    public List<RequestComplaintSubject> ComplaintSubjects { get; set; } = new();
    public List<RequestSignature> Signatures { get; set; } = new();
}

/// <summary>
/// یک امضاکنندهٔ سند؛ خواهان یا وکیل/نماینده/قیمِ او. با تأیید همهٔ ردیف‌ها سند نهایی می‌شود.
/// </summary>
public class RequestSignature
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RequestId { get; set; }
    public Guid? PartyId { get; set; }
    public Guid? AgentId { get; set; }
    public string SignerName { get; set; } = string.Empty;
    public string SignerRole { get; set; } = "Plaintiff";
    public string SignerRoleLabel { get; set; } = "خواهان";
    public string? RepresentedNames { get; set; }
    public int SortOrder { get; set; }
    public bool IsSigned { get; set; }
    public string? Code { get; set; }
    public DateTime? SignedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Request? Request { get; set; }
}

/// <summary>
/// وکیل، نماینده یا قیمِ سند؛ برای همهٔ خواهان‌ها یا برای خواهان‌های انتخاب‌شده.
/// </summary>
public class RequestAgent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RequestId { get; set; }
    public RequestAgentRole Role { get; set; } = RequestAgentRole.Lawyer;
    public int SortOrder { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? Job { get; set; }
    public string? NationalCode { get; set; }
    public string? Mobile { get; set; }
    public string? LicenseNumber { get; set; }
    public string? Relation { get; set; }
    public bool ForAllPlaintiffs { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Request? Request { get; set; }
    public List<RequestAgentPlaintiff> Plaintiffs { get; set; } = new();
}

/// <summary>
/// اتصال وکیل/نماینده/قیم به خواهان‌ها بر اساس کد ملی.
/// </summary>
public class RequestAgentPlaintiff
{
    public Guid AgentId { get; set; }
    public string NationalCode { get; set; } = string.Empty;
    public RequestAgent? Agent { get; set; }
}

public class RequestContact
{
    public Guid RequestId { get; set; }
    public Guid ContactId { get; set; }
    public Request? Request { get; set; }
    public Contact? Contact { get; set; }
}

public class Attachment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string StoredName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long Size { get; set; }
    public string Url { get; set; } = string.Empty;
    public string? Title { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class RequestAttachment
{
    public Guid RequestId { get; set; }
    public Guid AttachmentId { get; set; }
    public Request? Request { get; set; }
    public Attachment? Attachment { get; set; }
}

public class RequestEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RequestId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Actor { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Request? Request { get; set; }
}

public class OfficeTicket
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = string.Empty;
    public Guid RequestId { get; set; }
    public Guid OfficeId { get; set; }
    public Guid CitizenId { get; set; }
    public string Category { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public TicketStatus Status { get; set; } = TicketStatus.Open;
    public string? CloseReason { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ClosedAt { get; set; }
    public DateTime? DueAt { get; set; }

    public Request? Request { get; set; }
    public User? Office { get; set; }
    public User? Citizen { get; set; }
    public List<TicketMessage> Messages { get; set; } = new();
}

public class AuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ActorId { get; set; }
    public string ActorName { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string? Details { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class TicketMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TicketId { get; set; }
    public TicketAuthor Author { get; set; }
    public Guid AuthorId { get; set; }
    public string AuthorName { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public OfficeTicket? Ticket { get; set; }
    public List<TicketMessageAttachment> Attachments { get; set; } = new();
}

public class TicketMessageAttachment
{
    public Guid TicketMessageId { get; set; }
    public Guid AttachmentId { get; set; }

    public TicketMessage? TicketMessage { get; set; }
    public Attachment? Attachment { get; set; }
}

/// <summary>
/// نشست مشاورهٔ هوشمند؛ کارمزد ۱۴۰٬۰۰۰ تومانی، شرح کاربر و نتیجهٔ تحلیل/درخواست ساخته‌شده.
/// </summary>
public class AdvisorSession
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public long FeeAmount { get; set; } = 140_000;
    public bool IsPaid { get; set; }
    public DateTime? PaidAt { get; set; }
    public string? PaymentMethod { get; set; }
    public string? Description { get; set; }
    public string? AttachmentIdsJson { get; set; }
    public string? ConversationJson { get; set; }
    public Guid? RequestId { get; set; }
    public string? Kind { get; set; }
    public string? Summary { get; set; }
    public string? ResultJson { get; set; }
    public DateTime? AnalyzedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public User? User { get; set; }
}

public class AiUsageLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? UserId { get; set; }
    public Guid? SessionId { get; set; }
    public Guid? RequestId { get; set; }
    public string Operation { get; set; } = string.Empty;
    public string? Model { get; set; }
    public int PromptTokens { get; set; }
    public int CompletionTokens { get; set; }
    public int TotalTokens { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class BaleLinkCode
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string Code { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public User? User { get; set; }
}

public class BaleLoginCode
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string CodeHash { get; set; } = string.Empty;
    public int Attempts { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public User? User { get; set; }
}

/// <summary>یکی از تراکنش‌های کیف پول؛ مبلغ مثبت برای افزایش موجودی و منفی برای برداشت.</summary>
public class WalletTransaction
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public long Amount { get; set; }
    public long BalanceAfter { get; set; }
    public string Type { get; set; } = "TopUp";
    public string Title { get; set; } = string.Empty;
    public Guid? ReferenceId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public User? User { get; set; }
}
