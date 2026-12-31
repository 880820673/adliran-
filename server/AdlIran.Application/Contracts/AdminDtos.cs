namespace AdlIran.Application.Contracts;

public record PagedResultDto<T>(List<T> Items, int Total, int Page, int PageSize);

public record AdminDashboardDto(
    int TotalUsers,
    int Citizens,
    int Offices,
    int Admins,
    int TotalRequests,
    int OpenRequests,
    int CompletedRequests,
    int RejectedRequests,
    long PaidRevenue,
    long PendingRevenue,
    int OpenTickets,
    int TotalContacts,
    List<CountPointDto> StatusBreakdown,
    List<CountPointDto> Monthly,
    List<RequestSummaryDto> RecentRequests,
    List<AuditLogDto> RecentAudit,
    AdminAiUsageSummaryDto? AiUsage = null);

public record AiUsageBreakdownDto(
    string Key,
    string Label,
    int Calls,
    int PromptTokens,
    int CompletionTokens,
    int TotalTokens);

public record AiUsageDailyDto(
    string Key,
    string Label,
    int Calls,
    int PromptTokens,
    int CompletionTokens,
    int TotalTokens);

public record AiUsageUserDto(
    Guid? UserId,
    string Name,
    string? Mobile,
    int Calls,
    int TotalTokens);

public record AiUsageRecordDto(
    Guid Id,
    string Operation,
    string OperationLabel,
    string? Model,
    int PromptTokens,
    int CompletionTokens,
    int TotalTokens,
    DateTime CreatedAt,
    string? UserName,
    Guid? SessionId);

public record AdminAiUsageSummaryDto(
    int Year,
    int Month,
    string MonthLabel,
    int Calls,
    int PromptTokens,
    int CompletionTokens,
    int TotalTokens,
    List<AiUsageBreakdownDto> ByOperation);

public record AdminAiUsageDto(
    int Year,
    int Month,
    string MonthLabel,
    int Calls,
    int PromptTokens,
    int CompletionTokens,
    int TotalTokens,
    List<AiUsageBreakdownDto> ByOperation,
    List<AiUsageBreakdownDto> ByModel,
    List<AiUsageDailyDto> Daily,
    List<AiUsageUserDto> TopUsers,
    List<AiUsageRecordDto> Recent);

public record AdminUserDto(
    Guid Id,
    string Mobile,
    string FirstName,
    string LastName,
    string FullName,
    string? NationalCode,
    string Role,
    string RoleLabel,
    bool IsProfileComplete,
    DateTime CreatedAt,
    int RequestsCount,
    DateTime? LastRequestAt);

public record AdminUserRoleDto(string Role);

public record AdminResetPasswordDto(string Password);

public record AdminOfficeDto(
    Guid Id,
    string ManagerName,
    string Mobile,
    string? NationalCode,
    string? ProvinceName,
    string? CityName,
    string? Address,
    DateTime CreatedAt,
    int RequestsCount,
    int ActiveRequests,
    int CompletedRequests,
    int OpenTickets,
    int CompletionRate,
    DateTime? LastActivityAt,
    int? ProvinceId = null,
    int? CityId = null,
    string? OfficeCode = null);

public record AdminUpdateOfficeDto(
    string FirstName,
    string LastName,
    string Mobile,
    string? NationalCode,
    string? Address,
    int? ProvinceId = null,
    int? CityId = null,
    string? OfficeCode = null);

public record AdminCreateOfficeDto(
    string FirstName,
    string LastName,
    string Mobile,
    string Password,
    string? NationalCode,
    string? Address,
    int? ProvinceId = null,
    int? CityId = null,
    string? OfficeCode = null);

public record AdminSetStatusDto(string Status, string? Note);

public record AuditLogDto(
    Guid Id,
    Guid ActorId,
    string ActorName,
    string Action,
    string EntityType,
    string EntityId,
    string? Details,
    DateTime CreatedAt);

public record AdminBadgeDto(int OpenRequests, int OpenTickets, int Offices, int Users);
