using AdlIran.Application.Abstractions;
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
        string uploadsRootPath)
    {
        var provider = configuration["Database:Provider"] ?? "Sqlite";
        var connectionString = configuration.GetConnectionString("Default")
                               ?? "Data Source=Data/adliran.db";

        services.AddDbContext<AppDbContext>(options =>
        {
            if (string.Equals(provider, "SqlServer", StringComparison.OrdinalIgnoreCase))
            {
                options.UseSqlServer(connectionString, sql =>
                    sql.EnableRetryOnFailure(3));
            }
            else
            {
                options.UseSqlite(connectionString);
            }
        });

        services.AddScoped<IApplicationDbContext>(provider =>
            provider.GetRequiredService<AppDbContext>());

        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<IJwtService>(new JwtService(new JwtOptions(
            configuration["Jwt:Key"] ?? "AdlIran-Super-Secret-Key-For-Demo-2026-Change-Me!",
            configuration["Jwt:Issuer"] ?? "AdlIran",
            configuration["Jwt:Audience"] ?? "AdlIranClient")));

        services.AddSingleton<IFileStorage>(new LocalFileStorage(uploadsRootPath));

        return services;
    }

    public static void InitializeDatabase(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Database");

        var provider = configuration["Database:Provider"] ?? "Sqlite";
        var isSqlServer = string.Equals(provider, "SqlServer", StringComparison.OrdinalIgnoreCase);

        if (!isSqlServer)
        {
            var dataSource = db.Database.GetDbConnection().DataSource;
            if (!string.IsNullOrWhiteSpace(dataSource))
            {
                var directory = Path.GetDirectoryName(Path.GetFullPath(dataSource));
                if (!string.IsNullOrWhiteSpace(directory))
                {
                    Directory.CreateDirectory(directory);
                }
            }
        }

        db.Database.EnsureCreated();

        var migrateFromSqlite = bool.TryParse(configuration["Database:MigrateFromSqlite"], out var migrate) && migrate;
        if (isSqlServer && migrateFromSqlite)
        {
            var legacyPath = configuration["Database:LegacySqlitePath"] ?? "Data/adliran.db";
            SqliteToSqlServerMigrator.Migrate(db, legacyPath, logger);
        }

        var seedDemoData = !bool.TryParse(configuration["Database:SeedDemoData"], out var seed) || seed;
        if (seedDemoData)
        {
            DbSeeder.Seed(db);
        }

        SchemaUpgrader.Ensure(db, isSqlServer, logger);
        AdminSeeder.EnsureAdmin(db, configuration, logger);
    }
}
