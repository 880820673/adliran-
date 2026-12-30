using AdlIran.Application.Abstractions;
using AdlIran.Infrastructure.Ai;
using AdlIran.Infrastructure.Bale;
using AdlIran.Infrastructure.Persistence;
using AdlIran.Infrastructure.Security;
using AdlIran.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AdlIran.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        string uploadsRootPath,
        string privateRootPath)
    {
        var connectionString = configuration.GetConnectionString("Default")
                               ?? throw new InvalidOperationException("ConnectionStrings:Default is required.");

        // سطح سازگاری اختیاری برای SQL Server های قدیمی‌تر (مثلاً 2014 = 120) که OPENJSON ندارند
        var compatibilityLevel = configuration.GetValue<int?>("Database:CompatibilityLevel");

        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlServer(connectionString, sql =>
            {
                sql.EnableRetryOnFailure(3);
                if (compatibilityLevel is > 0)
                {
                    sql.UseCompatibilityLevel(compatibilityLevel.Value);
                }
            }));

        services.AddScoped<IApplicationDbContext>(provider =>
            provider.GetRequiredService<AppDbContext>());

        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<IJwtService>(new JwtService(new JwtOptions(
            configuration["Jwt:Key"] ?? "AdlIran-Super-Secret-Key-For-Demo-2026-Change-Me!",
            configuration["Jwt:Issuer"] ?? "AdlIran",
            configuration["Jwt:Audience"] ?? "AdlIranClient")));

        services.AddSingleton<IFileStorage>(new LocalFileStorage(uploadsRootPath));
        services.AddSingleton<IPrivateFileStorage>(new PrivateFileStorage(privateRootPath));

        services.AddHttpClient("bale", client => client.Timeout = TimeSpan.FromSeconds(5));
        services.AddSingleton<IBaleMessenger, BaleMessenger>();

        services.AddHttpClient("ai", client => client.Timeout = TimeSpan.FromSeconds(100));
        services.AddSingleton<IAiChatClient, OpenAiCompatibleChatClient>();

        return services;
    }

    public static void InitializeDatabase(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Database");

        db.Database.EnsureCreated();

        SchemaUpgrader.Ensure(db, logger);

        var seedDemoData = !bool.TryParse(configuration["Database:SeedDemoData"], out var seed) || seed;
        if (seedDemoData)
        {
            DbSeeder.Seed(db);
        }

        LocationSeeder.Ensure(db, logger);
        AdminSeeder.EnsureAdmin(db, configuration, logger);
    }
}
