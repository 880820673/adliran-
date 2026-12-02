using AdlIran.Domain;

namespace AdlIran.Application.Abstractions;

public record JwtOptions(string Key, string Issuer, string Audience);

public interface IJwtService
{
    string CreateToken(User user);
}
