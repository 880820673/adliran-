using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AdlIran.Infrastructure.Persistence;

/// <summary>
/// Applies small, idempotent schema additions for databases created before the
/// admin panel existed. EnsureCreated does not alter an existing schema.
/// </summary>
public static class SchemaUpgrader
{
    public static void Ensure(AppDbContext db, bool isSqlServer, ILogger logger)
    {
        if (isSqlServer)
        {
            db.Database.ExecuteSqlRaw(@"
IF OBJECT_ID(N'[AuditLogs]', N'U') IS NULL
BEGIN
    CREATE TABLE [AuditLogs] (
        [Id] uniqueidentifier NOT NULL,
        [ActorId] uniqueidentifier NOT NULL,
        [ActorName] nvarchar(200) NOT NULL,
        [Action] nvarchar(100) NOT NULL,
        [EntityType] nvarchar(100) NOT NULL,
        [EntityId] nvarchar(100) NOT NULL,
        [Details] nvarchar(2000) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_AuditLogs] PRIMARY KEY ([Id])
    );

    CREATE INDEX [IX_AuditLogs_CreatedAt] ON [AuditLogs] ([CreatedAt]);
END");
        }
        else
        {
            db.Database.ExecuteSqlRaw(@"
CREATE TABLE IF NOT EXISTS ""AuditLogs"" (
    ""Id"" TEXT NOT NULL CONSTRAINT ""PK_AuditLogs"" PRIMARY KEY,
    ""ActorId"" TEXT NOT NULL,
    ""ActorName"" TEXT NOT NULL,
    ""Action"" TEXT NOT NULL,
    ""EntityType"" TEXT NOT NULL,
    ""EntityId"" TEXT NOT NULL,
    ""Details"" TEXT NULL,
    ""CreatedAt"" TEXT NOT NULL
);

CREATE INDEX IF NOT EXISTS ""IX_AuditLogs_CreatedAt"" ON ""AuditLogs"" (""CreatedAt"");");
        }

        logger.LogInformation("Admin audit schema is ready.");
    }
}
