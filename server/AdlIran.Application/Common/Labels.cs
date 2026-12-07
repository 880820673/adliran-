using AdlIran.Domain;

namespace AdlIran.Application.Common;

public static class Labels
{
    public static string Role(UserRole role) => role switch
    {
        UserRole.Admin => "مدیر سامانه",
        UserRole.OfficeManager => "کارشناس دفتر",
        UserRole.Citizen => "شهروند",
        _ => role.ToString()
    };

    public static string IdentityStatusLabel(IdentityStatus status) => status switch
    {
        IdentityStatus.Pending => "در انتظار بررسی",
        IdentityStatus.Verified => "تأییدشده",
        IdentityStatus.Rejected => "ردشده",
        _ => "تأییدنشده"
    };

    public static string Kind(RequestKind kind) => kind switch
    {
        RequestKind.Ekharnameh => "اظهارنامه",
        RequestKind.Dadkhast => "دادخواست",
        RequestKind.Shekvaieh => "شکوائیه",
        RequestKind.Layeh => "لایحه",
        _ => kind.ToString()
    };

    public static string KindDescription(RequestKind kind) => kind switch
    {
        RequestKind.Ekharnameh => "سند رسمی برای اعلام، مطالبه، اخطار یا اطلاع‌رسانی یک موضوع حقوقی به شخص حقیقی یا حقوقی دیگر پیش از طرح دعوا در جریان روابط حقوقی. اظهارنامه ابزاری قانونی برای ثبت و ابلاغ درخواست‌ها، تعهدات یا مطالبات به‌صورت مستند و قابل استناد است.",
        RequestKind.Dadkhast => "درخواست رسمی طرح دعوای حقوقی در مراجع قضایی که به‌منظور مطالبه حق، اجرای تعهدات، جبران خسارت یا رسیدگی به اختلافات حقوقی تنظیم می‌شود. دادخواست شامل اطلاعات طرفین دعوا، خواسته، دلایل و مستندات بوده و آغازگر رسیدگی در پرونده‌های حقوقی است.",
        RequestKind.Shekvaieh => "درخواست رسمی برای اعلام وقوع جرم و آغاز رسیدگی کیفری توسط مراجع قضایی یا دادسرا. شکوائیه شامل مشخصات شاکی، مشتکی‌عنه، موضوع شکایت، مطلعین و گواهان، شرح واقعه و مستندات مرتبط بوده و مبنای شروع فرآیند تعقیب کیفری منتهی قرار می‌گیرد.",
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
        RequestStatus.AwaitingCourtFee => "در انتظار پرداخت هزینه دادرسی",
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
        ContactKind.IranianNatural => "شخص حقیقی ایرانی",
        ContactKind.ForeignNatural => "شخص حقیقی خارجی",
        ContactKind.IranianLegal => "شخص حقوقی ایرانی",
        _ => kind.ToString()
    };

    public static string PartyType(RequestPartyType type) => type switch
    {
        RequestPartyType.NaturalIranian => "شخص حقیقی ایرانی",
        RequestPartyType.NaturalForeign => "شخص حقیقی خارجی",
        RequestPartyType.LegalIranian => "شخص حقوقی ایرانی",
        _ => type.ToString()
    };

    public static string PartyRole(RequestPartyRole role) => role switch
    {
        RequestPartyRole.Plaintiff => "خواهان",
        RequestPartyRole.Defendant => "طرف مقابل",
        RequestPartyRole.Witness => "مطلع و گواه",
        _ => role.ToString()
    };

    public static string AgentRole(RequestAgentRole role) => role switch
    {
        RequestAgentRole.Lawyer => "وکیل",
        RequestAgentRole.Representative => "نماینده",
        RequestAgentRole.Guardian => "قیم",
        _ => role.ToString()
    };

    public static string CaseLookupModeLabel(CaseLookupMode mode) => mode switch
    {
        Domain.CaseLookupMode.FileNumber => "شماره پرونده و ردیف فرعی",
        Domain.CaseLookupMode.ArchiveNumber => "شماره بایگانی",
        _ => mode.ToString()
    };

    public static string CaseCategoryLabel(CaseCategory category) => category switch
    {
        Domain.CaseCategory.GeneralCivil => "دعاوی عمومی حقوقی",
        Domain.CaseCategory.Family => "دعاوی خانواده",
        _ => category.ToString()
    };

    public static string ClaimCostTypeLabel(ClaimCostType type) => type switch
    {
        Domain.ClaimCostType.Fixed => "مبلغ معین",
        Domain.ClaimCostType.RealEstate => "اموال غیرمنقول",
        Domain.ClaimCostType.Movable => "اموال منقول",
        Domain.ClaimCostType.None => "بدون مبلغ",
        _ => type.ToString()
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
        RequestStatus.AwaitingCourtFee => "پرداخت هزینه دادرسی",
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
        RequestStatus.PaymentConfirmed => "پرداخت شما تأیید شده و منتظر تأیید امضا توسط مدیر دفتر است.",
        RequestStatus.AwaitingCourtFee => "شناسه پرداخت را در سامانه آپ بپردازید و از طریق تیکت به مدیر دفتر اعلام کنید.",
        RequestStatus.AwaitingSignature => "پیامک امضا را دریافت و فوراً از طریق تیکت به مدیر دفتر اعلام کنید؛ مهلت فقط ۲ دقیقه است.",
        RequestStatus.Completed => "سند نهایی صادر شده و رمز تأیید امضا در تیکت پرونده اعلام شده است.",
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
        RequestStatus.AwaitingCourtFee => 85,
        RequestStatus.AwaitingSignature => 92,
        RequestStatus.Completed => 100,
        RequestStatus.Rejected => 45,
        RequestStatus.Archived => 100,
        _ => 0
    };

    public static int CurrentStep(RequestStatus status) => status switch
    {
        RequestStatus.Draft => 1,
        RequestStatus.AwaitingOffice => 6,
        RequestStatus.AcceptedByOffice => 6,
        RequestStatus.NeedsRevision => 3,
        RequestStatus.Revised => 6,
        RequestStatus.AwaitingPayment => 5,
        RequestStatus.PaymentConfirmed => 7,
        RequestStatus.AwaitingCourtFee => 7,
        RequestStatus.AwaitingSignature => 8,
        RequestStatus.Completed => 9,
        RequestStatus.Rejected => 6,
        RequestStatus.Archived => 9,
        _ => 1
    };
}
