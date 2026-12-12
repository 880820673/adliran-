using AdlIran.Domain;
using AdlIran.Infrastructure.Security;

namespace AdlIran.Infrastructure.Persistence;

public static class DbSeeder
{
    public static void Seed(AppDbContext db)
    {
        if (db.Provinces.Any())
        {
            return;
        }

        var provinces = new List<Province>
        {
            new() { Id = 1, Name = "تهران", Cities = new List<City> { new() { Id = 101, Name = "تهران" }, new() { Id = 102, Name = "شهریار" }, new() { Id = 103, Name = "اسلامشهر" } } },
            new() { Id = 2, Name = "خراسان رضوی", Cities = new List<City> { new() { Id = 201, Name = "مشهد" }, new() { Id = 202, Name = "نیشابور" }, new() { Id = 203, Name = "سبزوار" } } },
            new() { Id = 3, Name = "اصفهان", Cities = new List<City> { new() { Id = 301, Name = "اصفهان" }, new() { Id = 302, Name = "کاشان" } } },
            new() { Id = 4, Name = "فارس", Cities = new List<City> { new() { Id = 401, Name = "شیراز" }, new() { Id = 402, Name = "مرودشت" } } },
            new() { Id = 5, Name = "آذربایجان شرقی", Cities = new List<City> { new() { Id = 501, Name = "تبریز" }, new() { Id = 502, Name = "مراغه" } } },
            new() { Id = 6, Name = "خوزستان", Cities = new List<City> { new() { Id = 601, Name = "اهواز" }, new() { Id = 602, Name = "آبادان" } } },
            new() { Id = 7, Name = "مازندران", Cities = new List<City> { new() { Id = 701, Name = "ساری" }, new() { Id = 702, Name = "بابلسر" } } },
            new() { Id = 8, Name = "گیلان", Cities = new List<City> { new() { Id = 801, Name = "رشت" }, new() { Id = 802, Name = "لاهیجان" } } },
            new() { Id = 9, Name = "البرز", Cities = new List<City> { new() { Id = 901, Name = "کرج" }, new() { Id = 902, Name = "فردیس" } } },
            new() { Id = 10, Name = "کرمان", Cities = new List<City> { new() { Id = 1001, Name = "کرمان" }, new() { Id = 1002, Name = "رفسنجان" } } }
        };

        db.Provinces.AddRange(provinces);

        var citizen = new User
        {
            Id = Guid.Parse("11111111-1111-1111-1111-111111111111"),
            Mobile = "09121234567",
            PasswordHash = new PasswordHasher().Hash("123456"),
            FirstName = "حامد",
            LastName = "شریف زاده باجگیران",
            NationalCode = "0860132617",
            FatherName = "علی اکبر",
            Gender = "مرد",
            BirthDate = new DateTime(1990, 9, 21, 0, 0, 0, DateTimeKind.Utc),
            Address = "مشهد-کشاورز 3/16 پلاک 420",
            PostalCode = "9187954312",
            ProvinceId = 2,
            CityId = 201,
            IsProfileComplete = true,
            Role = UserRole.Citizen,
            CreatedAt = new DateTime(2025, 12, 1, 0, 0, 0, DateTimeKind.Utc)
        };

        var manager = new User
        {
            Id = Guid.Parse("22222222-2222-2222-2222-222222222222"),
            Mobile = "09120000000",
            PasswordHash = new PasswordHasher().Hash("123456"),
            FirstName = "مجتبی",
            LastName = "اسلامی نژاد",
            NationalCode = "0012345679",
            Gender = "مرد",
            ProvinceId = 2,
            CityId = 201,
            IsProfileComplete = true,
            Role = UserRole.OfficeManager,
            CreatedAt = new DateTime(2025, 11, 1, 0, 0, 0, DateTimeKind.Utc)
        };

        var sara = new User
        {
            Id = Guid.Parse("33333333-3333-3333-3333-333333333333"),
            Mobile = "09123334444",
            FirstName = "سارا",
            LastName = "احمدی",
            NationalCode = "0923456783",
            Gender = "زن",
            ProvinceId = 1,
            CityId = 101,
            IsProfileComplete = true,
            Role = UserRole.Citizen
        };

        var reza = new User
        {
            Id = Guid.Parse("44444444-4444-4444-4444-444444444444"),
            Mobile = "09125556666",
            FirstName = "رضا",
            LastName = "کریمی",
            NationalCode = "0456789014",
            Gender = "مرد",
            ProvinceId = 4,
            CityId = 401,
            IsProfileComplete = true,
            Role = UserRole.Citizen
        };

        db.Users.AddRange(citizen, manager, sara, reza);

        var mojtaba = new Contact
        {
            Id = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            UserId = citizen.Id,
            Kind = ContactKind.IranianNatural,
            FirstName = "مجتبی",
            LastName = "اسلامی",
            NationalCode = "0942470771",
            Gender = "مرد",
            Mobile = "09151234567",
            ProvinceId = 1,
            CityId = 101,
            Address = "تهران، خیابان ولیعصر، پلاک ۱۲",
            CreatedAt = new DateTime(2026, 11, 20, 9, 0, 0, DateTimeKind.Utc)
        };

        var maeti = new Contact
        {
            Id = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
            UserId = citizen.Id,
            Kind = ContactKind.IranianNatural,
            FirstName = "معتی",
            LastName = "اسلامی",
            NationalCode = "0069876543",
            Gender = "مرد",
            Mobile = "09361112233",
            ProvinceId = 2,
            CityId = 201,
            Address = "مشهد، بلوار وکیل‌آباد، پلاک ۸",
            CreatedAt = new DateTime(2026, 11, 21, 9, 0, 0, DateTimeKind.Utc)
        };

        db.Contacts.AddRange(mojtaba, maeti);

        var activeRequest = new Request
        {
            Id = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd"),
            TrackingCode = "ADL-1405-00012",
            UserId = citizen.Id,
            Kind = RequestKind.Ekharnameh,
            ApplicantType = ApplicantType.Self,
            Status = RequestStatus.Draft,
            CurrentStep = 3,
            Amount = 400_000,
            Subject = "اخطار پیش از طرح دعوا",
            CreatedAt = new DateTime(2026, 11, 23, 7, 30, 0, DateTimeKind.Utc),
            UpdatedAt = new DateTime(2026, 11, 23, 7, 30, 0, DateTimeKind.Utc)
        };
        activeRequest.RequestContacts.Add(new RequestContact { RequestId = activeRequest.Id, ContactId = maeti.Id });
        activeRequest.Events.Add(new RequestEvent { RequestId = activeRequest.Id, Title = "ایجاد درخواست", Description = "اظهارنامه جدید ایجاد شد.", Actor = "حامد شریف زاده باجگیران", CreatedAt = activeRequest.CreatedAt });

        var paidRequest = new Request
        {
            Id = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee"),
            TrackingCode = "ADL-1405-00009",
            UserId = citizen.Id,
            Kind = RequestKind.Ekharnameh,
            ApplicantType = ApplicantType.Self,
            Status = RequestStatus.AwaitingPayment,
            CurrentStep = 3,
            Amount = 400_000,
            Subject = "مطالبه وجه چک",
            Content = "با سلام، احتراماً به استحضار می‌رساند اینجانب درخواست مطالبه وجه چک به مبلغ ۵۰ میلیون تومان را دارم.",
            CreatedAt = new DateTime(2026, 11, 22, 10, 15, 0, DateTimeKind.Utc),
            UpdatedAt = new DateTime(2026, 11, 22, 10, 20, 0, DateTimeKind.Utc)
        };
        paidRequest.RequestContacts.Add(new RequestContact { RequestId = paidRequest.Id, ContactId = mojtaba.Id });
        paidRequest.Events.Add(new RequestEvent { RequestId = paidRequest.Id, Title = "ثبت درخواست", Description = "اطلاعات درخواست تکمیل شد.", Actor = "حامد شریف زاده باجگیران", CreatedAt = paidRequest.UpdatedAt });

        db.Requests.AddRange(activeRequest, paidRequest);

        var officeRequest = new Request
        {
            Id = Guid.Parse("99999999-9999-9999-9999-999999999999"),
            TrackingCode = "ADL-1405-00015",
            UserId = sara.Id,
            Kind = RequestKind.Dadkhast,
            ApplicantType = ApplicantType.Lawyer,
            Status = RequestStatus.AwaitingOffice,
            CurrentStep = 2,
            Amount = 650_000,
            IsPaid = true,
            Subject = "الزام به تنظیم سند رسمی",
            Content = "درخواست صدور حکم بر الزام خوانده به تنظیم سند رسمی ملک واقع در تهران.",
            OfficeCode = "2401",
            CreatedAt = new DateTime(2026, 11, 28, 9, 40, 0, DateTimeKind.Utc),
            UpdatedAt = new DateTime(2026, 11, 28, 9, 45, 0, DateTimeKind.Utc),
            SubmittedAt = new DateTime(2026, 11, 28, 9, 45, 0, DateTimeKind.Utc),
            PaidAt = new DateTime(2026, 11, 28, 9, 44, 0, DateTimeKind.Utc)
        };
        officeRequest.Events.Add(new RequestEvent { RequestId = officeRequest.Id, Title = "ارسال به دفتر قضایی", Description = "هزینه پرداخت و درخواست به کارتابل دفتر ارسال شد.", Actor = "سارا احمدی", CreatedAt = officeRequest.SubmittedAt.Value });

        var officeRequest2 = new Request
        {
            Id = Guid.Parse("88888888-8888-8888-8888-888888888888"),
            TrackingCode = "ADL-1405-00016",
            UserId = reza.Id,
            Kind = RequestKind.Shekvaieh,
            ApplicantType = ApplicantType.Representative,
            Status = RequestStatus.AwaitingOffice,
            CurrentStep = 2,
            Amount = 350_000,
            IsPaid = true,
            Subject = "کلاهبرداری اینترنتی",
            Content = "شکایت علیه شخصی که از طریق شبکه‌های اجتماعی اقدام به دریافت وجه کرده است.",
            CreatedAt = new DateTime(2026, 11, 29, 12, 10, 0, DateTimeKind.Utc),
            UpdatedAt = new DateTime(2026, 11, 29, 12, 20, 0, DateTimeKind.Utc),
            SubmittedAt = new DateTime(2026, 11, 29, 12, 20, 0, DateTimeKind.Utc),
            PaidAt = new DateTime(2026, 11, 29, 12, 19, 0, DateTimeKind.Utc)
        };
        officeRequest2.Events.Add(new RequestEvent { RequestId = officeRequest2.Id, Title = "ارسال به دفتر قضایی", Description = "هزینه پرداخت و درخواست به کارتابل دفتر ارسال شد.", Actor = "رضا کریمی", CreatedAt = officeRequest2.SubmittedAt.Value });

        db.Requests.AddRange(officeRequest, officeRequest2);

        var now = DateTime.UtcNow;

        var acceptedRequest = new Request
        {
            Id = Guid.Parse("66666666-6666-6666-6666-666666666666"),
            TrackingCode = "ADL-1405-00021",
            UserId = sara.Id,
            Kind = RequestKind.Layeh,
            ApplicantType = ApplicantType.Lawyer,
            Status = RequestStatus.AcceptedByOffice,
            OfficeId = manager.Id,
            CurrentStep = 2,
            Amount = 300_000,
            IsPaid = true,
            Subject = "اعتراض به قرار کارشناسی پرونده",
            Content = "با سلام، به استحضار می‌رساند اینجانب به عنوان وکیل خواهان، به قرار کارشناسی صادره معترض بوده و تقاضای ارجاع به کارشناس دیگر را دارم.",
            OfficeCode = "4448",
            CreatedAt = now.AddDays(-1),
            UpdatedAt = now.AddHours(-2),
            SubmittedAt = now.AddDays(-1),
            PaidAt = now.AddDays(-1),
            AcceptedAt = now.AddHours(-3),
            DueAt = now.AddHours(11)
        };
        acceptedRequest.Events.Add(new RequestEvent
        {
            RequestId = acceptedRequest.Id,
            Title = "پذیرش درخواست توسط دفتر",
            Description = "درخواست از استخر درخواست‌های باز برداشته شد.",
            Actor = "مجتبی اسلامی نژاد",
            CreatedAt = acceptedRequest.AcceptedAt!.Value
        });

        var revisionRequest = new Request
        {
            Id = Guid.Parse("55555555-5555-5555-5555-555555555555"),
            TrackingCode = "ADL-1405-00023",
            UserId = reza.Id,
            Kind = RequestKind.Layeh,
            ApplicantType = ApplicantType.Self,
            Status = RequestStatus.NeedsRevision,
            OfficeId = manager.Id,
            CurrentStep = 2,
            Amount = 300_000,
            IsPaid = true,
            Subject = "لایحه دفاعیه در پرونده کلاهبرداری",
            Content = "با سلام، در خصوص پرونده مطروحه توضیحات اینجانب به شرح زیر تقدیم می‌گردد.",
            RevisionNote = "عنوان و متن لایحه ناقص است؛ لطفاً شرح کامل و مستندات پرداخت را بارگذاری کنید.",
            OfficeCode = "4448",
            CreatedAt = now.AddDays(-2),
            UpdatedAt = now.AddHours(-5),
            SubmittedAt = now.AddDays(-2),
            PaidAt = now.AddDays(-2),
            AcceptedAt = now.AddDays(-1),
            DueAt = now.AddHours(37)
        };
        revisionRequest.Events.Add(new RequestEvent
        {
            RequestId = revisionRequest.Id,
            Title = "اعلام نیازمند اصلاح",
            Description = revisionRequest.RevisionNote,
            Actor = "مجتبی اسلامی نژاد",
            CreatedAt = revisionRequest.UpdatedAt
        });

        var completedRequest = new Request
        {
            Id = Guid.Parse("44444444-4444-4444-4444-444444444444"),
            TrackingCode = "ADL-1405-00011",
            UserId = sara.Id,
            Kind = RequestKind.Dadkhast,
            ApplicantType = ApplicantType.Lawyer,
            Status = RequestStatus.Completed,
            OfficeId = manager.Id,
            CurrentStep = 5,
            Amount = 650_000,
            IsPaid = true,
            Subject = "مطالبه وجه چک",
            Content = "درخواست صدور حکم بر مطالبه وجه چک به مبلغ ۵۰ میلیون تومان.",
            OfficeCode = "4448",
            CreatedAt = now.AddDays(-9),
            UpdatedAt = now.AddDays(-6),
            SubmittedAt = now.AddDays(-9),
            PaidAt = now.AddDays(-9),
            AcceptedAt = now.AddDays(-8),
            ReviewedAt = now.AddDays(-7),
            SignedAt = now.AddDays(-6),
            DueAt = now.AddDays(-7)
        };
        completedRequest.Events.Add(new RequestEvent
        {
            RequestId = completedRequest.Id,
            Title = "امضای الکترونیکی",
            Description = "سند توسط درخواست‌کننده امضا و نهایی شد.",
            Actor = "سارا احمدی",
            CreatedAt = completedRequest.SignedAt!.Value
        });

        db.Requests.AddRange(acceptedRequest, revisionRequest, completedRequest);

        var ticket1 = new OfficeTicket
        {
            Id = Guid.Parse("a1111111-1111-1111-1111-111111111111"),
            Code = "TK-1405-10021",
            RequestId = acceptedRequest.Id,
            OfficeId = manager.Id,
            CitizenId = sara.Id,
            Category = "هماهنگی تماس و امضای الکترونیکی",
            Subject = "هماهنگی زمان تماس برای امضای لایحه",
            Description = "برای نهایی‌سازی لایحه لازم است زمان تماس با وکیل هماهنگ شود.",
            Status = TicketStatus.Answered,
            CreatedAt = now.AddHours(-20),
            UpdatedAt = now.AddHours(-4),
            DueAt = now.AddHours(20)
        };
        ticket1.Messages.Add(new TicketMessage
        {
            TicketId = ticket1.Id,
            Author = TicketAuthor.Office,
            AuthorId = manager.Id,
            AuthorName = "مجتبی اسلامی نژاد",
            Body = "با سلام، لطفاً برای هماهنگی زمان امضای الکترونیکی روز و ساعت مناسب خود را اعلام کنید.",
            CreatedAt = now.AddHours(-20)
        });
        ticket1.Messages.Add(new TicketMessage
        {
            TicketId = ticket1.Id,
            Author = TicketAuthor.Citizen,
            AuthorId = sara.Id,
            AuthorName = "سارا احمدی",
            Body = "سلام، روزهای شنبه تا چهارشنبه بعد از ساعت ۱۶ امکان تماس وجود دارد.",
            CreatedAt = now.AddHours(-4)
        });

        var ticket2 = new OfficeTicket
        {
            Id = Guid.Parse("a2222222-2222-2222-2222-222222222222"),
            Code = "TK-1405-10023",
            RequestId = revisionRequest.Id,
            OfficeId = manager.Id,
            CitizenId = reza.Id,
            Category = "اصلاح اطلاعات درخواست",
            Subject = "ناقص بودن عنوان و متن لایحه",
            Description = "عنوان و متن لایحه ناقص است و نیاز به اصلاح دارد.",
            Status = TicketStatus.InProgress,
            CreatedAt = now.AddHours(-6),
            UpdatedAt = now.AddHours(-5),
            DueAt = now.AddHours(42)
        };
        ticket2.Messages.Add(new TicketMessage
        {
            TicketId = ticket2.Id,
            Author = TicketAuthor.Office,
            AuthorId = manager.Id,
            AuthorName = "مجتبی اسلامی نژاد",
            Body = revisionRequest.RevisionNote!,
            CreatedAt = now.AddHours(-6)
        });

        var ticket3 = new OfficeTicket
        {
            Id = Guid.Parse("a3333333-3333-3333-3333-333333333333"),
            Code = "TK-1405-10011",
            RequestId = completedRequest.Id,
            OfficeId = manager.Id,
            CitizenId = sara.Id,
            Category = "تکمیل مدارک و مستندات",
            Subject = "تکمیل مدارک پیوست دادخواست",
            Description = "کپی مصدق چک و مدارک هویتی برای تکمیل پرونده دریافت شد.",
            Status = TicketStatus.Closed,
            CloseReason = "مدارک مورد نیاز دریافت و پرونده تکمیل شد.",
            CreatedAt = now.AddDays(-8),
            UpdatedAt = now.AddDays(-7),
            ClosedAt = now.AddDays(-7),
            DueAt = now.AddDays(-6)
        };
        ticket3.Messages.Add(new TicketMessage
        {
            TicketId = ticket3.Id,
            Author = TicketAuthor.Office,
            AuthorId = manager.Id,
            AuthorName = "مجتبی اسلامی نژاد",
            Body = "لطفاً کپی مصدق چک و مدارک هویتی را بارگذاری کنید.",
            CreatedAt = now.AddDays(-8)
        });
        ticket3.Messages.Add(new TicketMessage
        {
            TicketId = ticket3.Id,
            Author = TicketAuthor.Citizen,
            AuthorId = sara.Id,
            AuthorName = "سارا احمدی",
            Body = "مدارک بارگذاری شد. با تشکر.",
            CreatedAt = now.AddDays(-7).AddHours(2)
        });

        db.OfficeTickets.AddRange(ticket1, ticket2, ticket3);

        db.SaveChanges();
    }
}

