using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using AdlIran.Api.Domain;
using Microsoft.IdentityModel.Tokens;

namespace AdlIran.Api.Infrastructure;

public class JwtService(IConfiguration configuration)
{
    private readonly string _key = configuration["Jwt:Key"] ?? "AdlIran-Super-Secret-Key-For-Demo-2026-Change-Me!";
    private readonly string _issuer = configuration["Jwt:Issuer"] ?? "AdlIran";
    private readonly string _audience = configuration["Jwt:Audience"] ?? "AdlIranClient";

    public string CreateToken(User user)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.MobilePhone, user.Mobile),
            new(ClaimTypes.Name, $"{user.FirstName} {user.LastName}".Trim()),
            new(ClaimTypes.Role, user.Role.ToString())
        };

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_key)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _issuer,
            audience: _audience,
            claims: claims,
            expires: DateTime.UtcNow.AddDays(7),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

public static class ClaimsExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? principal.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return Guid.TryParse(value, out var id) ? id : Guid.Empty;
    }

    public static bool IsManager(this ClaimsPrincipal principal) =>
        principal.IsInRole(nameof(UserRole.OfficeManager));
}

public static class PasswordHasher
{
    public static string Hash(string password)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(password + "::AdlIran"));
        return Convert.ToBase64String(bytes);
    }
}
