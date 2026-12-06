namespace AdlIran.Domain;

public enum UserRole
{
    Citizen = 0,
    OfficeManager = 1,
    Admin = 2
}

/// <summary>وضعیت تأیید هویت کاربر (تطبیق چهره با کارت ملی).</summary>
public enum IdentityStatus
{
    Unverified = 0,
    Pending = 1,
    Verified = 2,
    Rejected = 3
}

public enum RequestKind
{
    Ekharnameh = 0,
    Dadkhast = 1,
    Shekvaieh = 2,
    Layeh = 3
}

public enum ApplicantType
{
    Self = 0,
    Lawyer = 1,
    Representative = 2
}

/// <summary>
/// نقش وکیل، نماینده یا قیم در سند.
/// </summary>
public enum RequestAgentRole
{
    Lawyer = 1,
    Representative = 2,
    Guardian = 3
}

public enum RequestStatus
{
    Draft = 0,
    AwaitingPayment = 1,
    AwaitingOffice = 2,
    AwaitingSignature = 3,
    Completed = 4,
    Rejected = 5,
    AcceptedByOffice = 6,
    NeedsRevision = 7,
    Revised = 8,
    PaymentConfirmed = 9,
    Archived = 10,
    AwaitingCourtFee = 11
}

public enum TicketStatus
{
    Open = 0,
    InProgress = 1,
    Answered = 2,
    Closed = 3
}

public enum TicketAuthor
{
    Citizen = 0,
    Office = 1,
    System = 2
}

public enum ContactKind
{
    IranianNatural = 0,
    ForeignNatural = 1,
    IranianLegal = 2
}
