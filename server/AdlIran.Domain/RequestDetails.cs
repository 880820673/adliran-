namespace AdlIran.Domain;

/// <summary>
/// نقش طرف درخواست: خواهان، خوانده/مشتکی‌عنه یا مطلع و گواه.
/// </summary>
public enum RequestPartyRole
{
    Plaintiff = 0,
    Defendant = 1,
    Witness = 2
}

public enum RequestPartyType
{
    NaturalIranian = 1,
    NaturalForeign = 2,
    LegalIranian = 3
}

/// <summary>
/// نحوهٔ واکشی پرونده در لایحه.
/// </summary>
public enum CaseLookupMode
{
    FileNumber = 1,
    ArchiveNumber = 2
}

/// <summary>
/// موضوع پرونده در دادخواست.
/// </summary>
public enum CaseCategory
{
    GeneralCivil = 1,
    Family = 2
}

public enum ClaimCostType
{
    Fixed = 1,
    RealEstate = 2,
    Movable = 3,
    /// <summary>این خواسته مبلغ ندارد.</summary>
    None = 4
}

/// <summary>
/// طرف درخواست (خوانده، مشتکی‌عنه یا مطلع و گواه).
/// </summary>
public class RequestParty
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RequestId { get; set; }
    public RequestPartyRole Role { get; set; } = RequestPartyRole.Defendant;
    public RequestPartyType Type { get; set; } = RequestPartyType.NaturalIranian;
    public int SortOrder { get; set; }

    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? CompanyName { get; set; }
    public string? NationalCode { get; set; }
    public string? LegalId { get; set; }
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

    // نمایندهٔ قانونی شخص حقوقی
    public string? RepFirstName { get; set; }
    public string? RepLastName { get; set; }
    public string? RepNationalCode { get; set; }
    public string? RepGender { get; set; }
    public DateTime? RepBirthDate { get; set; }
    public string? RepFatherName { get; set; }
    public string? RepMobile { get; set; }
    public string? RepAddress { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Request? Request { get; set; }
    public Province? Province { get; set; }
    public City? City { get; set; }
}

/// <summary>
/// خواستهٔ سند.
/// </summary>
public class RequestClaim
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RequestId { get; set; }
    public int SortOrder { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsFinancial { get; set; } = true;
    public bool IsProperty { get; set; }
    public ClaimCostType CostType { get; set; } = ClaimCostType.Fixed;
    public long? Amount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Request? Request { get; set; }
    public List<RequestClaimDocument> Documents { get; set; } = new();
}

/// <summary>
/// منضم اجباری یک خواسته؛ فایل آن در مرحلهٔ ضمائم بارگذاری می‌شود.
/// </summary>
public class RequestClaimDocument
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ClaimId { get; set; }
    public int SortOrder { get; set; }
    public string Title { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public RequestClaim? Claim { get; set; }
}

/// <summary>
/// موضوع خواسته که در پنل مدیریت تعریف می‌شود.
/// </summary>
public class ClaimSubject
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    public bool IsFinancial { get; set; } = true;
    public bool IsProperty { get; set; }
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }

    /// <summary>این موضوع در دادخواست نمایش داده شود.</summary>
    public bool ForDadkhast { get; set; }

    /// <summary>این موضوع در شکوائیه نمایش داده شود.</summary>
    public bool ForShekvaieh { get; set; }

    /// <summary>این موضوع در لایحه نمایش داده شود.</summary>
    public bool ForLayeh { get; set; }

    /// <summary>این موضوع در اظهارنامه نمایش داده شود.</summary>
    public bool ForEkharnameh { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<ClaimSubjectDocument> Documents { get; set; } = new();
}

/// <summary>
/// منضم اجباری تعریف‌شده برای یک موضوع خواسته.
/// </summary>
public class ClaimSubjectDocument
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SubjectId { get; set; }
    public int SortOrder { get; set; }
    public string Title { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ClaimSubject? Subject { get; set; }
}

/// <summary>
/// موضوع شکایت در شکوائیه.
/// </summary>
public class RequestComplaintSubject
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RequestId { get; set; }
    public int SortOrder { get; set; }
    public string Subject { get; set; } = string.Empty;
    public DateTime? CrimeDate { get; set; }
    public int? ProvinceId { get; set; }
    public int? CityId { get; set; }
    public string? Place { get; set; }
    public long? FinancialLoss { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Request? Request { get; set; }
    public Province? Province { get; set; }
    public City? City { get; set; }
}

/// <summary>
/// اطلاعات پرونده (لایحه) و مراجع قضایی/انتظامی (دادخواست و شکوائیه).
/// </summary>
public class RequestCaseInfo
{
    public Guid RequestId { get; set; }

    public CaseLookupMode? LookupMode { get; set; }
    public string? CaseNumber { get; set; }
    public string? CaseSubRow { get; set; }
    public string? ArchiveNumber { get; set; }

    public CaseCategory? Category { get; set; }
    public int? ProvinceId { get; set; }
    public int? CityId { get; set; }
    public string? CourtName { get; set; }

    public int? PoliceProvinceId { get; set; }
    public int? PoliceCityId { get; set; }
    public string? PoliceStation { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public Request? Request { get; set; }
    public Province? Province { get; set; }
    public City? City { get; set; }
    public Province? PoliceProvince { get; set; }
    public City? PoliceCity { get; set; }
}
