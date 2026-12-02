using AdlIran.Api.Extensions;
using AdlIran.Application.Contracts;
using AdlIran.Application.Services;

namespace AdlIran.Api.Endpoints;

public static class ContactEndpoints
{
    public static void MapContactEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/contacts").RequireAuthorization().WithTags("Contacts");

        group.MapGet("", async (HttpContext context, ContactService contacts, CancellationToken cancellationToken) =>
            Results.Ok(await contacts.GetContactsAsync(context.User.GetUserId(), cancellationToken)));

        group.MapGet("/{id:guid}", async (Guid id, HttpContext context, ContactService contacts, CancellationToken cancellationToken) =>
            Results.Ok(await contacts.GetContactAsync(context.User.GetUserId(), id, cancellationToken)));

        group.MapPost("", async (SaveContactDto request, HttpContext context, ContactService contacts, CancellationToken cancellationToken) =>
            Results.Ok(await contacts.CreateContactAsync(context.User.GetUserId(), request, cancellationToken)));

        group.MapPut("/{id:guid}", async (Guid id, SaveContactDto request, HttpContext context, ContactService contacts, CancellationToken cancellationToken) =>
            Results.Ok(await contacts.UpdateContactAsync(context.User.GetUserId(), id, request, cancellationToken)));

        group.MapDelete("/{id:guid}", async (Guid id, HttpContext context, ContactService contacts, CancellationToken cancellationToken) =>
        {
            await contacts.DeleteContactAsync(context.User.GetUserId(), id, cancellationToken);
            return Results.NoContent();
        });
    }
}
