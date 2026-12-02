using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using AdlIran.Domain;

namespace AdlIran.Api.Extensions;

public static class ClaimsPrincipalExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? principal.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return Guid.TryParse(value, out var id) ? id : Guid.Empty;
    }

    public static bool IsManager(this ClaimsPrincipal principal) =>
        principal.IsInRole(nameof(UserRole.OfficeManager));

    public static bool IsAdmin(this ClaimsPrincipal principal) =>
        principal.IsInRole(nameof(UserRole.Admin));
}
