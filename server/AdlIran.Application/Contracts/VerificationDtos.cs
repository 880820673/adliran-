namespace AdlIran.Application.Contracts;

public record VerificationStatusDto(
    string Status,
    string StatusLabel,
    double? Score,
    DateTime? SubmittedAt,
    DateTime? ReviewedAt,
    string? Note,
    bool CanSubmit);

public record VerificationSubmitResultDto(Guid Id, string Status, string StatusLabel);

public record AdminVerificationDto(
    Guid Id,
    Guid UserId,
    string UserName,
    string Mobile,
    string? NationalCode,
    string Status,
    string StatusLabel,
    double? Score,
    string CardUrl,
    string SelfieUrl,
    DateTime CreatedAt,
    DateTime? ReviewedAt,
    string? ReviewerName,
    string? Note);
