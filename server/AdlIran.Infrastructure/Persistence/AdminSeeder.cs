using AdlIran.Domain;
using AdlIran.Infrastructure.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AdlIran.Infrastructure.Persistence;

public static class AdminSeeder
{
    public static void EnsureAdmin(AppDbContext db, IConfiguration configuration, ILogger logger)
    {
        if (db.Users.Any(user => user.Role == UserRole.Admin))
        {
            return;
        }

        var mobile = (configuration["Admin:Mobile"] ?? "09121111111").Trim();
        var password = configuration["Admin:Password"] ?? "123456";
        var firstName = configuration["Admin:FirstName"] ?? "مدیر";
        var lastName = configuration["Admin:LastName"] ?? "سامانه";

        var existing = db.Users.FirstOrDefault(user => user.Mobile == mobile);
        if (existing is not null)
        {
            existing.Role = UserRole.Admin;
            existing.IsProfileComplete = true;
            db.SaveChanges();
            logger.LogWarning("Existing user {Mobile} was promoted to the admin role.", mobile);
            return;
        }

        db.Users.Add(new User
        {
            Mobile = mobile,
            FirstName = firstName,
            LastName = lastName,
            PasswordHash = new PasswordHasher().Hash(password),
            Role = UserRole.Admin,
            IsProfileComplete = true,
            CreatedAt = DateTime.UtcNow
        });

        db.SaveChanges();
        logger.LogInformation("Admin user {Mobile} was created.", mobile);
    }
}
