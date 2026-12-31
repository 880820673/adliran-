using AdlIran.Api.Extensions;
using AdlIran.Application.Contracts;
using AdlIran.Application.Services;

namespace AdlIran.Api.Endpoints;

public static class AdminEndpoints
{
    public static void MapAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin")
            .RequireAuthorization("Admin")
            .WithTags("Admin");

        group.MapGet("/dashboard", async (AdminService admin, CancellationToken cancellationToken) =>
            Results.Ok(await admin.GetDashboardAsync(cancellationToken)));

        group.MapGet("/ai-usage", async (
            AdminService admin,
            CancellationToken cancellationToken,
            int? year = null,
            int? month = null) =>
            Results.Ok(await admin.GetAiUsageAsync(year, month, cancellationToken)));

        group.MapGet("/badges", async (AdminService admin, CancellationToken cancellationToken) =>
            Results.Ok(await admin.GetBadgesAsync(cancellationToken)));

        group.MapGet("/users", async (
            AdminService admin,
            CancellationToken cancellationToken,
            string? search = null,
            string? role = null,
            int page = 1,
            int pageSize = 20) =>
            Results.Ok(await admin.GetUsersAsync(search, role, page, pageSize, cancellationToken)));

        group.MapPut("/users/{id:guid}/role", async (
            Guid id,
            AdminUserRoleDto request,
            HttpContext context,
            AdminService admin,
            CancellationToken cancellationToken) =>
            Results.Ok(await admin.UpdateUserRoleAsync(
                context.User.GetUserId(),
                context.User.Identity?.Name,
                id,
                request.Role,
                cancellationToken)));

        group.MapPost("/users/{id:guid}/reset-password", async (
            Guid id,
            AdminResetPasswordDto request,
            HttpContext context,
            AdminService admin,
            CancellationToken cancellationToken) =>
        {
            await admin.ResetUserPasswordAsync(
                context.User.GetUserId(),
                context.User.Identity?.Name,
                id,
                request.Password,
                cancellationToken);

            return Results.Ok(new { success = true });
        });

        group.MapGet("/requests", async (
            AdminService admin,
            CancellationToken cancellationToken,
            string? search = null,
            string? status = null,
            string? kind = null,
            string? paid = null,
            int page = 1,
            int pageSize = 20) =>
            Results.Ok(await admin.GetRequestsAsync(search, status, kind, paid, page, pageSize, cancellationToken)));

        group.MapGet("/requests/{id:guid}", async (
            Guid id,
            AdminService admin,
            CancellationToken cancellationToken) =>
            Results.Ok(await admin.GetRequestAsync(id, cancellationToken)));

        group.MapPost("/requests/{id:guid}/status", async (
            Guid id,
            AdminSetStatusDto request,
            HttpContext context,
            AdminService admin,
            CancellationToken cancellationToken) =>
            Results.Ok(await admin.SetRequestStatusAsync(
                context.User.GetUserId(),
                context.User.Identity?.Name,
                id,
                request,
                cancellationToken)));

        group.MapGet("/offices", async (
            AdminService admin,
            CancellationToken cancellationToken,
            string? search = null) =>
            Results.Ok(await admin.GetOfficesAsync(search, cancellationToken)));

        group.MapPost("/offices", async (
            AdminCreateOfficeDto request,
            HttpContext context,
            AdminService admin,
            CancellationToken cancellationToken) =>
            Results.Ok(await admin.CreateOfficeAsync(
                context.User.GetUserId(),
                context.User.Identity?.Name,
                request,
                cancellationToken)));

        group.MapPut("/offices/{id:guid}", async (
            Guid id,
            AdminUpdateOfficeDto request,
            HttpContext context,
            AdminService admin,
            CancellationToken cancellationToken) =>
            Results.Ok(await admin.UpdateOfficeAsync(
                context.User.GetUserId(),
                context.User.Identity?.Name,
                id,
                request,
                cancellationToken)));

        group.MapGet("/audit", async (
            AdminService admin,
            CancellationToken cancellationToken,
            string? search = null,
            int page = 1,
            int pageSize = 20) =>
            Results.Ok(await admin.GetAuditAsync(search, page, pageSize, cancellationToken)));

        group.MapGet("/claim-subjects", async (
            ClaimSubjectService subjects,
            CancellationToken cancellationToken) =>
            Results.Ok(await subjects.GetAllAsync(cancellationToken)));

        group.MapPost("/claim-subjects", async (
            SaveClaimSubjectDto request,
            ClaimSubjectService subjects,
            CancellationToken cancellationToken) =>
            Results.Ok(await subjects.CreateAsync(request, cancellationToken)));

        group.MapPut("/claim-subjects/{id:guid}", async (
            Guid id,
            SaveClaimSubjectDto request,
            ClaimSubjectService subjects,
            CancellationToken cancellationToken) =>
            Results.Ok(await subjects.UpdateAsync(id, request, cancellationToken)));

        group.MapDelete("/claim-subjects/{id:guid}", async (
            Guid id,
            ClaimSubjectService subjects,
            CancellationToken cancellationToken) =>
        {
            await subjects.DeleteAsync(id, cancellationToken);
            return Results.Ok(new { success = true });
        });
    }
}
