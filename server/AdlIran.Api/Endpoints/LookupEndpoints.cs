using AdlIran.Api.Contracts;
using AdlIran.Api.Data;
using AdlIran.Api.Domain;
using AdlIran.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AdlIran.Api.Endpoints;

public static class LookupEndpoints
{
    public static void MapLookupEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/lookups", async (AppDbContext db) =>
        {
            var provinces = await db.Provinces
                .Include(p => p.Cities)
                .OrderBy(p => p.Id)
                .Select(p => new ProvinceDto(p.Id, p.Name, p.Cities.OrderBy(c => c.Id).Select(c => new CityDto(c.Id, c.Name)).ToList()))
                .ToListAsync();

            var subjects = new List<SubjectDto>
            {
                new(1, "مطالبه وجه"),
                new(2, "الزام به تنظیم سند"),
                new(3, "تخلیه ملک"),
                new(4, "مطالبه خسارت"),
                new(5, "اخطار پیش از طرح دعوا"),
                new(6, "فسخ قرارداد"),
                new(7, "سایر")
            };

            var kinds = Enum.GetValues<RequestKind>()
                .Select(k => new OptionDto(k.ToString(), Labels.Kind(k)))
                .ToList();

            var applicantTypes = Enum.GetValues<ApplicantType>()
                .Select(a => new OptionDto(a.ToString(), Labels.Applicant(a)))
                .ToList();

            var contactKinds = Enum.GetValues<ContactKind>()
                .Select(k => new OptionDto(k.ToString(), Labels.ContactKindLabel(k)))
                .ToList();

            var genders = new List<OptionDto>
            {
                new("مرد", "مرد"),
                new("زن", "زن")
            };

            return Results.Ok(new LookupDto(provinces, subjects, kinds, applicantTypes, contactKinds, genders));
        }).WithTags("Lookups");
    }
}
