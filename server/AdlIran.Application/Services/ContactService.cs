using AdlIran.Application.Abstractions;
using AdlIran.Application.Common;
using AdlIran.Application.Contracts;
using AdlIran.Domain;
using Microsoft.EntityFrameworkCore;

namespace AdlIran.Application.Services;

public class ContactService(IApplicationDbContext db)
{
    public async Task<List<ContactDto>> GetContactsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var contacts = await db.Contacts
            .Where(c => c.UserId == userId)
            .Include(c => c.Province)
            .Include(c => c.City)
            .OrderByDescending(c => c.CreatedAt)
            .ToListAsync(cancellationToken);

        return contacts.Select(c => c.ToDto()).ToList();
    }

    public async Task<ContactDto> GetContactAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
    {
        var contact = await db.Contacts
            .Include(c => c.Province)
            .Include(c => c.City)
            .FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId, cancellationToken);

        if (contact is null)
        {
            throw AppErrors.NotFound();
        }

        return contact.ToDto();
    }

    public async Task<ContactDto> CreateContactAsync(Guid userId, SaveContactDto request, CancellationToken cancellationToken = default)
    {
        var validation = Validate(request);
        if (validation is not null)
        {
            throw AppErrors.BadRequest(validation);
        }

        var contact = new Contact { UserId = userId, Kind = request.Kind };
        Apply(contact, request);
        db.Contacts.Add(contact);
        await db.SaveChangesAsync(cancellationToken);

        return await LoadDtoAsync(contact.Id, cancellationToken);
    }

    public async Task<ContactDto> UpdateContactAsync(Guid userId, Guid id, SaveContactDto request, CancellationToken cancellationToken = default)
    {
        var contact = await db.Contacts.FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId, cancellationToken);
        if (contact is null)
        {
            throw AppErrors.NotFound();
        }

        var validation = Validate(request);
        if (validation is not null)
        {
            throw AppErrors.BadRequest(validation);
        }

        contact.Kind = request.Kind;
        Apply(contact, request);
        await db.SaveChangesAsync(cancellationToken);

        return await LoadDtoAsync(contact.Id, cancellationToken);
    }

    public async Task DeleteContactAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
    {
        var contact = await db.Contacts.FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId, cancellationToken);
        if (contact is null)
        {
            throw AppErrors.NotFound();
        }

        var used = await db.RequestContacts.AnyAsync(rc => rc.ContactId == id, cancellationToken);
        if (used)
        {
            throw AppErrors.BadRequest("این مخاطب در یک درخواست استفاده شده و قابل حذف نیست.");
        }

        db.Contacts.Remove(contact);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<ContactDto> LoadDtoAsync(Guid id, CancellationToken cancellationToken)
    {
        var saved = await db.Contacts
            .Include(c => c.Province)
            .Include(c => c.City)
            .FirstAsync(c => c.Id == id, cancellationToken);

        return saved.ToDto();
    }

    private static string? Validate(SaveContactDto request)
    {
        if (!string.IsNullOrWhiteSpace(request.Mobile) && !IdentityValidation.IsValidMobile(request.Mobile))
        {
            return "شماره همراه معتبر نیست.";
        }

        switch (request.Kind)
        {
            case ContactKind.IranianNatural:
                if (string.IsNullOrWhiteSpace(request.FirstName) || string.IsNullOrWhiteSpace(request.LastName))
                    return "نام و نام خانوادگی الزامی است.";
                if (!IdentityValidation.IsValidNationalCode(request.NationalCode))
                    return "کد ملی معتبر نیست؛ باید ۱۰ رقم و بدون تکرار باشد.";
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
                if (!IdentityValidation.IsValidLegalId(request.NationalCode))
                    return "شناسه ملی شخص حقوقی باید ۱۱ رقم باشد.";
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
        contact.Job = request.Job?.Trim();
        contact.Mobile = request.Mobile;
        contact.ProvinceId = request.ProvinceId;
        contact.CityId = request.CityId;
        contact.Address = request.Address;
    }
}
