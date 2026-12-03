using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AdlIran.Infrastructure.Persistence;

/// <summary>
/// Applies small, idempotent schema additions for databases created before the
/// admin panel and ticket attachments existed. EnsureCreated does not alter an existing schema.
/// </summary>
public static class SchemaUpgrader
{
    public static void Ensure(AppDbContext db, ILogger logger)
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
END

IF OBJECT_ID(N'[TicketMessageAttachments]', N'U') IS NULL
BEGIN
    CREATE TABLE [TicketMessageAttachments] (
        [TicketMessageId] uniqueidentifier NOT NULL,
        [AttachmentId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_TicketMessageAttachments] PRIMARY KEY ([TicketMessageId], [AttachmentId]),
        CONSTRAINT [FK_TicketMessageAttachments_TicketMessages] FOREIGN KEY ([TicketMessageId]) REFERENCES [TicketMessages] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_TicketMessageAttachments_Attachments] FOREIGN KEY ([AttachmentId]) REFERENCES [Attachments] ([Id])
    );

    CREATE INDEX [IX_TicketMessageAttachments_AttachmentId] ON [TicketMessageAttachments] ([AttachmentId]);
END");

        logger.LogInformation("Database schema is ready.");
    }
}
