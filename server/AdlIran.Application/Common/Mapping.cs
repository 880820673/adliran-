using System.Text.Json;
using AdlIran.Application.Contracts;
using AdlIran.Domain;

namespace AdlIran.Application.Common;

public static class Mapping
{
    public static UserDto ToDto(this User user) => new(
        user.Id,
        user.Mobile,
        user.FirstName,
        user.LastName,
        $"{user.FirstName} {user.LastName}".Trim(),
        user.NationalCode,
        user.FatherName,
        user.Job,
        user.Gender,
        user.BirthDate,
        user.Address,
        user.PostalCode,
        user.ProvinceId,
        user.Province?.Name,
        user.CityId,
        user.City?.Name,
        user.IsProfileComplete,
        user.Role.ToString(),
        Labels.Role(user.Role),
        user.IdentityStatus.ToString(),
        Labels.IdentityStatusLabel(user.IdentityStatus));

    public static ContactDto ToDto(this Contact contact)
    {
        var displayName = contact.Kind == ContactKind.IranianLegal
            ? contact.CompanyName ?? "شخص حقوقی"
            : $"{contact.FirstName} {contact.LastName}".Trim();

        return new ContactDto(
            contact.Id,
            contact.Kind.ToString(),
            Labels.ContactKindLabel(contact.Kind),
            displayName,
            contact.FirstName,
            contact.LastName,
            contact.CompanyName,
            contact.NationalCode,
            contact.FidaCode,
            contact.RegistrationNumber,
            contact.RegistrationDate,
            contact.Gender,
            contact.BirthDate,
            contact.FatherName,
            contact.Job,
            contact.Mobile,
            contact.ProvinceId,
            contact.Province?.Name,
            contact.CityId,
            contact.City?.Name,
            contact.Address,
            contact.CreatedAt);
    }

    public static AttachmentDto ToDto(this Attachment attachment) => new(
        attachment.Id,
        attachment.FileName,
        attachment.Size,
        attachment.Url,
        attachment.ContentType,
        attachment.CreatedAt,
        attachment.Title);

    public static RequestSummaryDto ToSummary(this Request request)
    {
        var contacts = request.RequestContacts.Select(rc => rc.Contact).Where(c => c != null).ToList();
        var attachments = request.Attachments.Select(a => a.Attachment).Where(a => a != null).ToList();

        return new RequestSummaryDto(
            request.Id,
            request.TrackingCode,
            request.Kind.ToString(),
            Labels.Kind(request.Kind),
            request.Status.ToString(),
            Labels.Status(request.Status),
            request.Status == RequestStatus.Draft
                ? Math.Max(request.CurrentStep, 1)
                : Labels.CurrentStep(request.Status),
            Labels.StepTitle(request.Status),
            Labels.StepDescription(request.Status),
            Labels.Progress(request.Status),
            request.Subject,
            request.Content is null ? null : request.Content[..Math.Min(request.Content.Length, 120)],
            request.Amount,
            request.IsPaid,
            request.SubmittedAt,
            request.CreatedAt,
            request.UpdatedAt,
            contacts.Count,
            attachments.Count,
            $"{request.User?.FirstName} {request.User?.LastName}".Trim(),
            request.ApplicantType.ToString(),
            Labels.Applicant(request.ApplicantType),
            request.DueAt,
            request.Office is null ? null : $"دفتر {request.Office.FirstName} {request.Office.LastName}".Trim(),
            request.Tickets.Count,
            request.IsUrgent);
    }

    public static RequestDetailDto ToDetail(this Request request)
    {
        var contacts = request.RequestContacts
            .Select(rc => rc.Contact)
            .Where(c => c != null)
            .Select(c => c!.ToDto())
            .ToList();

        var attachments = request.Attachments
            .Select(a => a.Attachment)
            .Where(a => a != null)
            .Select(a => a!.ToDto())
            .ToList();

        var events = request.Events
            .OrderByDescending(e => e.CreatedAt)
            .Select(e => new RequestEventDto(e.Id, e.Title, e.Description, e.Actor, e.CreatedAt))
            .ToList();

        var tickets = request.Tickets
            .OrderByDescending(t => t.UpdatedAt)
            .Select(t =>
            {
                var messages = t.Messages
                    .OrderBy(m => m.CreatedAt)
                    .Select(m => new TicketMessageDto(
                        m.Id,
                        m.Author.ToString(),
                        Labels.TicketAuthorLabel(m.Author),
                        string.IsNullOrWhiteSpace(m.AuthorName) ? Labels.TicketAuthorLabel(m.Author) : m.AuthorName,
                        m.Body,
                        m.CreatedAt,
                        m.Attachments
                            .Select(a => a.Attachment)
                            .Where(a => a is not null)
                            .Select(a => a!.ToDto())
                            .ToList()))
                    .ToList();

                var officeName = $"{t.Office?.FirstName} {t.Office?.LastName}".Trim();
                var lastMessage = messages.LastOrDefault();

                return new CitizenTicketDto(
                    t.Id,
                    t.Code,
                    t.Category,
                    t.Subject,
                    t.Description,
                    t.Status.ToString(),
                    Labels.TicketStatusLabel(t.Status),
                    t.CloseReason,
                    t.CreatedAt,
                    t.UpdatedAt,
                    t.ClosedAt,
                    t.DueAt,
                    string.IsNullOrWhiteSpace(officeName) ? "دفتر قضایی" : $"دفتر {officeName}",
                    t.Status != TicketStatus.Closed && lastMessage?.Author == nameof(TicketAuthor.Office),
                    messages);
            })
            .ToList();

        return new RequestDetailDto(
            request.Id,
            request.TrackingCode,
            request.Kind.ToString(),
            Labels.Kind(request.Kind),
            Labels.KindDescription(request.Kind),
            request.Status.ToString(),
            Labels.Status(request.Status),
            request.Status == RequestStatus.Draft
                ? Math.Max(request.CurrentStep, 1)
                : Labels.CurrentStep(request.Status),
            Labels.Progress(request.Status),
            request.Subject,
            request.Content,
            request.Amount,
            request.IsPaid,
            null,
            request.CourtFeePaymentCode,
            request.ApplicantType.ToString(),
            Labels.Applicant(request.ApplicantType),
            request.OfficeCode,
            request.PowerOfAttorneyUrl,
            request.RepresentativeDocUrl,
            request.CreatedAt,
            request.UpdatedAt,
            request.PaidAt,
            request.SubmittedAt,
            request.SignedAt,
            request.ReviewNote,
            request.User!.ToDto(),
            contacts,
            attachments,
            events,
            request.DueAt,
            request.AcceptedAt,
            request.RevisionNote,
            request.OfficeId != null,
            request.Office is null ? null : $"{request.Office.FirstName} {request.Office.LastName}".Trim(),
            tickets,
            request.CaseInfo.ToDto(),
            request.Parties.OrderBy(p => p.SortOrder).Select(p => p.ToDto()).ToList(),
            request.Agents.OrderBy(a => a.SortOrder).Select(a => a.ToDto()).ToList(),
            request.Claims.OrderBy(c => c.SortOrder).Select(c => c.ToDto()).ToList(),
            request.ComplaintSubjects.OrderBy(c => c.SortOrder).Select(c => c.ToDto()).ToList(),
            request.OtherDocuments,
            request.ExpertOpinionRequested,
            request.Signatures.OrderBy(s => s.SortOrder).Select(s => s.ToDto()).ToList(),
            request.FinalDocumentUrl,
            request.FinalDocumentName,
            request.FinalDocumentCode,
            request.TargetOfficeId,
            request.TargetOffice is null
                ? null
                : $"{request.TargetOffice.FirstName} {request.TargetOffice.LastName}".Trim(),
            request.DispatchMode,
            request.SakhaTrackingCode,
            request.DraftDocumentUrl,
            request.DraftDocumentName,
            request.DraftApprovedAt,
            request.SignatureCode,
            request.SignatureCodeSubmittedAt,
            request.IsUrgent,
            request.ReturnedFromOfficeName,
            ParseTitles(request.RequiredDocumentsJson),
            request.PaymentMethod);
    }

    public static List<string> ParseTitles(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<string>>(json)?
                .Select(title => title?.Trim())
                .Where(title => !string.IsNullOrWhiteSpace(title))
                .Select(title => title!)
                .Distinct()
                .ToList() ?? [];
        }
        catch
        {
            return json.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        }
    }

    public static RequestSignatureDto ToDto(this RequestSignature signature) => new(
        signature.Id,
        signature.PartyId,
        signature.AgentId,
        signature.SignerName,
        signature.SignerRole,
        signature.SignerRoleLabel,
        signature.RepresentedNames,
        signature.SortOrder,
        signature.IsSigned,
        signature.Code,
        signature.SignedAt);

    public static OfficeTicketSummaryDto ToSummary(this OfficeTicket ticket)
    {
        var lastMessage = ticket.Messages
            .OrderByDescending(m => m.CreatedAt)
            .ThenByDescending(m => m.Id)
            .FirstOrDefault();

        return new OfficeTicketSummaryDto(
            ticket.Id,
            ticket.Code,
            ticket.RequestId,
            ticket.Request?.TrackingCode ?? string.Empty,
            ticket.Request is null ? string.Empty : Labels.Kind(ticket.Request.Kind),
            ticket.Request?.Subject,
            $"{ticket.Citizen?.FirstName} {ticket.Citizen?.LastName}".Trim(),
            ticket.Citizen?.Mobile,
            ticket.Category,
            ticket.Subject,
            ticket.Status.ToString(),
            Labels.TicketStatusLabel(ticket.Status),
            ticket.CloseReason,
            ticket.CreatedAt,
            ticket.UpdatedAt,
            ticket.ClosedAt,
            ticket.DueAt,
            $"{ticket.Office?.FirstName} {ticket.Office?.LastName}".Trim(),
            ticket.Messages.Count,
            lastMessage?.Author.ToString(),
            ticket.Status != TicketStatus.Closed && lastMessage?.Author == TicketAuthor.Citizen);
    }

    public static OfficeTicketDetailDto ToDetail(this OfficeTicket ticket) => new(
        ticket.Id,
        ticket.Code,
        ticket.RequestId,
        ticket.Request?.TrackingCode ?? string.Empty,
        ticket.Request is null ? string.Empty : Labels.Kind(ticket.Request.Kind),
        ticket.Request?.Subject,
        $"{ticket.Citizen?.FirstName} {ticket.Citizen?.LastName}".Trim(),
        ticket.Citizen?.Mobile,
        ticket.Category,
        ticket.Subject,
        ticket.Description,
        ticket.Status.ToString(),
        Labels.TicketStatusLabel(ticket.Status),
        ticket.CloseReason,
        ticket.CreatedAt,
        ticket.UpdatedAt,
        ticket.ClosedAt,
        ticket.DueAt,
        $"{ticket.Office?.FirstName} {ticket.Office?.LastName}".Trim(),
        ticket.Messages.OrderBy(m => m.CreatedAt).Select(m => new TicketMessageDto(
            m.Id,
            m.Author.ToString(),
            Labels.TicketAuthorLabel(m.Author),
            m.AuthorName,
            m.Body,
            m.CreatedAt,
            m.Attachments
                .Select(a => a.Attachment)
                .Where(a => a is not null)
                .Select(a => a!.ToDto())
                .ToList())).ToList());

    public static RequestCaseInfoDto? ToDto(this RequestCaseInfo? info)
    {
        if (info is null)
        {
            return null;
        }

        return new RequestCaseInfoDto(
            info.LookupMode?.ToString(),
            info.LookupMode is null ? null : Labels.CaseLookupModeLabel(info.LookupMode.Value),
            info.CaseNumber,
            info.CaseSubRow,
            info.ArchiveNumber,
            info.Category?.ToString(),
            info.Category is null ? null : Labels.CaseCategoryLabel(info.Category.Value),
            info.ProvinceId,
            info.Province?.Name,
            info.CityId,
            info.City?.Name,
            info.CourtName,
            info.PoliceProvinceId,
            info.PoliceProvince?.Name,
            info.PoliceCityId,
            info.PoliceCity?.Name,
            info.PoliceStation);
    }

    public static RequestPartyDto ToDto(this RequestParty party)
    {
        var displayName = party.Type == RequestPartyType.LegalIranian
            ? party.CompanyName ?? "شخص حقوقی"
            : $"{party.FirstName} {party.LastName}".Trim();

        return new RequestPartyDto(
            party.Id,
            party.Role.ToString(),
            Labels.PartyRole(party.Role),
            party.Type.ToString(),
            Labels.PartyType(party.Type),
            displayName,
            party.FirstName,
            party.LastName,
            party.CompanyName,
            party.NationalCode,
            party.LegalId,
            party.RegistrationNumber,
            party.RegistrationDate,
            party.Gender,
            party.BirthDate,
            party.FatherName,
            party.Job,
            party.Mobile,
            party.ProvinceId,
            party.Province?.Name,
            party.CityId,
            party.City?.Name,
            party.Address,
            party.RepFirstName,
            party.RepLastName,
            party.RepNationalCode,
            party.RepGender,
            party.RepBirthDate,
            party.RepFatherName,
            party.RepMobile,
            party.RepAddress);
    }

    public static RequestAgentDto ToDto(this RequestAgent agent)
    {
        var displayName = $"{agent.FirstName} {agent.LastName}".Trim();
        if (string.IsNullOrWhiteSpace(displayName))
        {
            displayName = Labels.AgentRole(agent.Role);
        }

        return new RequestAgentDto(
            agent.Id,
            agent.Role.ToString(),
            Labels.AgentRole(agent.Role),
            displayName,
            agent.FirstName,
            agent.LastName,
            agent.Job,
            agent.NationalCode,
            agent.Mobile,
            agent.LicenseNumber,
            agent.Relation,
            agent.ForAllPlaintiffs,
            agent.Plaintiffs.Select(p => p.NationalCode).ToList(),
            agent.CreatedAt);
    }

    public static RequestClaimDto ToDto(this RequestClaim claim) => new(
        claim.Id,
        claim.Subject,
        claim.Description,
        claim.IsFinancial,
        claim.IsProperty,
        claim.CostType.ToString(),
        Labels.ClaimCostTypeLabel(claim.CostType),
        claim.Amount,
        claim.Documents.OrderBy(d => d.SortOrder).Select(d => d.Title).ToList());

    public static RequestComplaintSubjectDto ToDto(this RequestComplaintSubject subject) => new(
        subject.Id,
        subject.Subject,
        subject.CrimeDate,
        subject.ProvinceId,
        subject.Province?.Name,
        subject.CityId,
        subject.City?.Name,
        subject.Place,
        subject.FinancialLoss);
}
