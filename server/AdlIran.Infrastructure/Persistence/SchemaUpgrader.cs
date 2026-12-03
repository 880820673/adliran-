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
END

IF COL_LENGTH(N'Users', N'BaleChatId') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [Users] ADD [BaleChatId] nvarchar(64) NULL');
END

IF COL_LENGTH(N'Users', N'BaleLinkedAt') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [Users] ADD [BaleLinkedAt] datetime2 NULL');
END

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'IX_Users_BaleChatId' AND [object_id] = OBJECT_ID(N'[Users]'))
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Users_BaleChatId] ON [Users] ([BaleChatId]) WHERE [BaleChatId] IS NOT NULL');
END

IF OBJECT_ID(N'[BaleLinkCodes]', N'U') IS NULL
BEGIN
    CREATE TABLE [BaleLinkCodes] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [Code] nvarchar(32) NOT NULL,
        [ExpiresAt] datetime2 NOT NULL,
        [UsedAt] datetime2 NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_BaleLinkCodes] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_BaleLinkCodes_Users] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );

    CREATE UNIQUE INDEX [IX_BaleLinkCodes_Code] ON [BaleLinkCodes] ([Code]);
    CREATE INDEX [IX_BaleLinkCodes_ExpiresAt] ON [BaleLinkCodes] ([ExpiresAt]);
END

IF OBJECT_ID(N'[BaleLoginCodes]', N'U') IS NULL
BEGIN
    CREATE TABLE [BaleLoginCodes] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [CodeHash] nvarchar(512) NOT NULL,
        [Attempts] int NOT NULL,
        [ExpiresAt] datetime2 NOT NULL,
        [UsedAt] datetime2 NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_BaleLoginCodes] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_BaleLoginCodes_Users] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );

    CREATE INDEX [IX_BaleLoginCodes_UserId_CreatedAt] ON [BaleLoginCodes] ([UserId], [CreatedAt]);
END

IF OBJECT_ID(N'[BaleLoginRequests]', N'U') IS NULL
BEGIN
    CREATE TABLE [BaleLoginRequests] (
        [Id] uniqueidentifier NOT NULL,
        [Mobile] nvarchar(16) NOT NULL,
        [Code] nvarchar(32) NOT NULL,
        [ChatId] nvarchar(64) NULL,
        [Attempts] int NOT NULL,
        [ExpiresAt] datetime2 NOT NULL,
        [UsedAt] datetime2 NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_BaleLoginRequests] PRIMARY KEY ([Id])
    );

    CREATE UNIQUE INDEX [IX_BaleLoginRequests_Code] ON [BaleLoginRequests] ([Code]);
    CREATE INDEX [IX_BaleLoginRequests_Mobile_CreatedAt] ON [BaleLoginRequests] ([Mobile], [CreatedAt]);
    CREATE INDEX [IX_BaleLoginRequests_ChatId] ON [BaleLoginRequests] ([ChatId]);
END");

        logger.LogInformation("Database schema is ready.");
    }
}
