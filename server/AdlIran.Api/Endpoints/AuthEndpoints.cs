using AdlIran.Api.Extensions;
using AdlIran.Application.Contracts;
using AdlIran.Application.Services;

namespace AdlIran.Api.Endpoints;

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth");

        group.MapPost("/request-code", async (MobileRequest request, AuthService auth, CancellationToken cancellationToken) =>
            Results.Ok(await auth.RequestCodeAsync(request.Mobile, cancellationToken)));

        group.MapPost("/verify-code", async (VerifyCodeRequest request, AuthService auth, CancellationToken cancellationToken) =>
            Results.Ok(await auth.VerifyCodeAsync(request.Mobile, request.Code, cancellationToken)));

        group.MapPost("/password", async (PasswordLoginRequest request, AuthService auth, CancellationToken cancellationToken) =>
            Results.Ok(await auth.LoginWithPasswordAsync(request.Mobile, request.Password, cancellationToken)));

        group.MapPost("/bale/start", async (MobileRequest request, AuthService auth, CancellationToken cancellationToken) =>
            Results.Ok(await auth.StartBaleLoginAsync(request.Mobile, cancellationToken)));

        group.MapPost("/bale/webapp", async (BaleWebAppRequest request, AuthService auth, CancellationToken cancellationToken) =>
            Results.Ok(await auth.LoginWithBaleWebAppAsync(request.InitData, cancellationToken)));

        group.MapGet("/me", async (HttpContext context, AuthService auth, CancellationToken cancellationToken) =>
                Results.Ok(await auth.GetCurrentUserAsync(context.User.GetUserId(), cancellationToken)))
            .RequireAuthorization();

        group.MapPut("/profile", async (ProfileDto request, HttpContext context, AuthService auth, CancellationToken cancellationToken) =>
                Results.Ok(await auth.UpdateProfileAsync(context.User.GetUserId(), request, cancellationToken)))
            .RequireAuthorization();
    }

    public record MobileRequest(string Mobile);
    public record VerifyCodeRequest(string Mobile, string Code);
    public record PasswordLoginRequest(string Mobile, string Password);
    public record BaleWebAppRequest(string InitData);
}
