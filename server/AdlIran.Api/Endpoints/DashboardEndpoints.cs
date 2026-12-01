using AdlIran.Api.Contracts;
using AdlIran.Api.Data;
using AdlIran.Api.Domain;
using AdlIran.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AdlIran.Api.Endpoints;

public static class DashboardEndpoints
{
    public static void MapDashboardEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/dashboard", async (HttpContext context, AppDbContext db) =>
        {
            var id = context.User.GetUserId();
            var user = await db.Users
                .Include(u => u.Province)
                .Include(u => u.City)
                .FirstOrDefaultAsync(u => u.Id == id);

            if (user is null)
            {
                return Results.NotFound();
            }

            var requests = await db.Requests
                .Where(r => r.UserId == id)
                .Include(r => r.User)
                .Include(r => r.Office)
                .Include(r => r.RequestContacts).ThenInclude(rc => rc.Contact)
                .Include(r => r.Attachments).ThenInclude(a => a.Attachment)
                .Include(r => r.Tickets)
                .OrderByDescending(r => r.UpdatedAt)
                .ToListAsync();

            var summaries = requests.Select(r => r.ToSummary()).ToList();

            var active = summaries.FirstOrDefault(s =>
                s.Status != nameof(RequestStatus.Completed) && s.Status != nameof(RequestStatus.Rejected));

            var contacts = (await db.Contacts
                    .Where(c => c.UserId == id)
                    .Include(c => c.Province)
                    .Include(c => c.City)
                    .OrderByDescending(c => c.CreatedAt)
                    .Take(4)
                    .ToListAsync())
                .Select(c => c.ToDto())
                .ToList();

            var dashboard = new DashboardDto(
                user.ToDto(),
                active,
                summaries,
                contacts,
                summaries.Count,
                summaries.Count(s => s.Status == nameof(RequestStatus.Completed)),
                summaries.Count(s => s.Status != nameof(RequestStatus.Completed) && s.Status != nameof(RequestStatus.Rejected)),
                0);

            return Results.Ok(dashboard);
        }).RequireAuthorization().WithTags("Dashboard");
    }
}
