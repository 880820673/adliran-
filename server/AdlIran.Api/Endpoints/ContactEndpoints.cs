using AdlIran.Api.Contracts;
using AdlIran.Api.Data;
using AdlIran.Api.Domain;
using AdlIran.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AdlIran.Api.Endpoints;

public static class ContactEndpoints
{
    public static void MapContactEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/contacts").RequireAuthorization().WithTags("Contacts");

        group.MapGet("", async (HttpContext context, AppDbContext db) =>
        {
            var id = context.User.GetUserId();
            var contacts = await db.Contacts
                .Where(c => c.UserId == id)
                .Include(c => c.Province)
                .Include(c => c.City)
                .OrderByDescending(c => c.CreatedAt)
                .ToListAsync();

            return Results.Ok(contacts.Select(c => c.ToDto()));
        });

        group.MapGet("/{id:guid}", async (Guid id, HttpContext context, AppDbContext db) =>
        {
            var userId = context.User.GetUserId();
            var contact = await db.Contacts
                .Include(c => c.Province)
                .Include(c => c.City)
                .FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId);

            return contact is null ? Results.NotFound() : Results.Ok(contact.ToDto());
        });

        group.MapPost("", async (SaveContactDto request, HttpContext context, AppDbContext db) =>
        {
            var userId = context.User.GetUserId();
            var validation = Validate(request);
            if (validation is not null)
            {
                return Results.BadRequest(new { message = validation });
            }

            var contact = new Contact { UserId = userId, Kind = request.Kind };
            Apply(contact, request);
            db.Contacts.Add(contact);
            await db.SaveChangesAsync();

            await db.Entry(contact).Reference(c => c.Province).LoadAsync();
            await db.Entry(contact).Reference(c => c.City).LoadAsync();

            return Results.Ok(contact.ToDto());
        });

        group.MapPut("/{id:guid}", async (Guid id, SaveContactDto request, HttpContext context, AppDbContext db) =>
        {
            var userId = context.User.GetUserId();
            var contact = await db.Contacts.FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId);
            if (contact is null)
            {
                return Results.NotFound();
            }

            var validation = Validate(request);
            if (validation is not null)
            {
                return Results.BadRequest(new { message = validation });
            }

            contact.Kind = request.Kind;
            Apply(contact, request);
            await db.SaveChangesAsync();

            await db.Entry(contact).Reference(c => c.Province).LoadAsync();
            await db.Entry(contact).Reference(c => c.City).LoadAsync();

            return Results.Ok(contact.ToDto());
        });

        group.MapDelete("/{id:guid}", async (Guid id, HttpContext context, AppDbContext db) =>
        {
            var userId = context.User.GetUserId();
            var contact = await db.Contacts.FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId);
            if (contact is null)
            {
                return Results.NotFound();
            }

            var used = await db.RequestContacts.AnyAsync(rc => rc.ContactId == id);
            if (used)
            {
                return Results.BadRequest(new { message = "این مخاطب در یک درخواست استفاده شده و قابل حذف نیست." });
            }

            db.Contacts.Remove(contact);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });
    }

    private static string? Validate(SaveContactDto request)
    {
        switch (request.Kind)
        {
            case ContactKind.IranianNatural:
                if (string.IsNullOrWhiteSpace(request.FirstName) || string.IsNullOrWhiteSpace(request.LastName))
                    return "نام و نام خانوادگی الزامی است.";
                if (string.IsNullOrWhiteSpace(request.NationalCode) || request.NationalCode.Length != 10)
                    return "کد ملی باید ۱۰ رقم باشد.";
                break;
            case ContactKind.ForeignNatural:
                if (string.IsNullOrWhiteSpace(request.FirstName) || string.IsNullOrWhiteSpace(request.LastName))
                    return "نام و نام خانوادگی الزامی است.";
                if (string.IsNullOrWhiteSpace(request.FidaCode))
                    return "شناسه فیدا الزامی است.";
                break;
            case ContactKind.IranianLegal:
                if (string.IsNullOrWhiteSpace(request.CompanyName))
                    return "نام شخص حقوقی الزامی است.";
                if (string.IsNullOrWhiteSpace(request.NationalCode))
                    return "شناسه ملی الزامی است.";
                break;
        }

        return null;
    }

    private static void Apply(Contact contact, SaveContactDto request)
    {
        contact.FirstName = request.FirstName?.Trim();
        contact.LastName = request.LastName?.Trim();
        contact.CompanyName = request.CompanyName?.Trim();
        contact.NationalCode = request.NationalCode?.Trim();
        contact.FidaCode = request.FidaCode?.Trim();
        contact.RegistrationNumber = request.RegistrationNumber?.Trim();
        contact.RegistrationDate = request.RegistrationDate;
        contact.Gender = request.Gender;
        contact.BirthDate = request.BirthDate;
        contact.FatherName = request.FatherName;
        contact.Mobile = request.Mobile;
        contact.ProvinceId = request.ProvinceId;
        contact.CityId = request.CityId;
        contact.Address = request.Address;
    }
}
