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

IF COL_LENGTH(N'Users', N'OfficeCode') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [Users] ADD [OfficeCode] nvarchar(16) NULL');
END

IF COL_LENGTH(N'Requests', N'TargetOfficeId') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [Requests] ADD [TargetOfficeId] uniqueidentifier NULL');
    EXEC(N'ALTER TABLE [Requests] ADD CONSTRAINT [FK_Requests_TargetOffice_Users] FOREIGN KEY ([TargetOfficeId]) REFERENCES [Users] ([Id])');
END

IF COL_LENGTH(N'Requests', N'DispatchMode') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [Requests] ADD [DispatchMode] nvarchar(16) NULL');
END

IF COL_LENGTH(N'Requests', N'IsUrgent') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [Requests] ADD [IsUrgent] bit NOT NULL CONSTRAINT [DF_Requests_IsUrgent] DEFAULT 0');
END

IF COL_LENGTH(N'Requests', N'ReturnedFromOfficeName') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [Requests] ADD [ReturnedFromOfficeName] nvarchar(200) NULL');
END

IF COL_LENGTH(N'Requests', N'RequiredDocumentsJson') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [Requests] ADD [RequiredDocumentsJson] nvarchar(max) NULL');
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

IF COL_LENGTH(N'Users', N'IdentityStatus') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [Users] ADD [IdentityStatus] int NOT NULL CONSTRAINT [DF_Users_IdentityStatus] DEFAULT 0');
END

IF COL_LENGTH(N'Users', N'IdentityVerifiedAt') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [Users] ADD [IdentityVerifiedAt] datetime2 NULL');
END

IF COL_LENGTH(N'Requests', N'OtherDocuments') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [Requests] ADD [OtherDocuments] nvarchar(max) NULL');
END

IF COL_LENGTH(N'Requests', N'ExpertOpinionRequested') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [Requests] ADD [ExpertOpinionRequested] bit NOT NULL CONSTRAINT [DF_Requests_ExpertOpinionRequested] DEFAULT 0');
END

IF COL_LENGTH(N'Requests', N'FinalDocumentUrl') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [Requests] ADD [FinalDocumentUrl] nvarchar(500) NULL');
END

IF COL_LENGTH(N'Requests', N'FinalDocumentName') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [Requests] ADD [FinalDocumentName] nvarchar(255) NULL');
END

IF COL_LENGTH(N'Requests', N'FinalDocumentCode') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [Requests] ADD [FinalDocumentCode] nvarchar(100) NULL');
END

IF COL_LENGTH(N'Requests', N'FinalDocumentUploadedAt') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [Requests] ADD [FinalDocumentUploadedAt] datetime2 NULL');
END

IF COL_LENGTH(N'Requests', N'CourtFeePaymentCode') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [Requests] ADD [CourtFeePaymentCode] nvarchar(50) NULL');
END

IF COL_LENGTH(N'Requests', N'SakhaTrackingCode') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [Requests] ADD [SakhaTrackingCode] nvarchar(100) NULL');
END

IF COL_LENGTH(N'Requests', N'DraftDocumentUrl') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [Requests] ADD [DraftDocumentUrl] nvarchar(500) NULL');
END

IF COL_LENGTH(N'Requests', N'DraftDocumentName') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [Requests] ADD [DraftDocumentName] nvarchar(255) NULL');
END

IF COL_LENGTH(N'Requests', N'DraftApprovedAt') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [Requests] ADD [DraftApprovedAt] datetime2 NULL');
END

IF COL_LENGTH(N'Requests', N'SignatureCode') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [Requests] ADD [SignatureCode] nvarchar(50) NULL');
END

IF COL_LENGTH(N'Requests', N'SignatureCodeSubmittedAt') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [Requests] ADD [SignatureCodeSubmittedAt] datetime2 NULL');
END

IF COL_LENGTH(N'Users', N'Job') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [Users] ADD [Job] nvarchar(100) NULL');
END

IF COL_LENGTH(N'Contacts', N'Job') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [Contacts] ADD [Job] nvarchar(100) NULL');
END

IF COL_LENGTH(N'RequestParties', N'Job') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [RequestParties] ADD [Job] nvarchar(100) NULL');
END

IF COL_LENGTH(N'RequestAgents', N'Job') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [RequestAgents] ADD [Job] nvarchar(100) NULL');
END

IF COL_LENGTH(N'Attachments', N'Title') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [Attachments] ADD [Title] nvarchar(200) NULL');
END

IF OBJECT_ID(N'[IdentityVerifications]', N'U') IS NULL
BEGIN
    CREATE TABLE [IdentityVerifications] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [Status] int NOT NULL,
        [Score] float NULL,
        [CardImage] nvarchar(200) NULL,
        [SelfieImage] nvarchar(200) NULL,
        [LivenessData] nvarchar(max) NULL,
        [Note] nvarchar(1000) NULL,
        [ReviewedBy] uniqueidentifier NULL,
        [ReviewerName] nvarchar(200) NULL,
        [ReviewedAt] datetime2 NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_IdentityVerifications] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_IdentityVerifications_Users] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );

    CREATE INDEX [IX_IdentityVerifications_UserId_CreatedAt] ON [IdentityVerifications] ([UserId], [CreatedAt]);
    CREATE INDEX [IX_IdentityVerifications_Status] ON [IdentityVerifications] ([Status]);
END

IF OBJECT_ID(N'[RequestCaseInfos]', N'U') IS NULL
BEGIN
    CREATE TABLE [RequestCaseInfos] (
        [RequestId] uniqueidentifier NOT NULL,
        [LookupMode] int NULL,
        [CaseNumber] nvarchar(max) NULL,
        [CaseSubRow] nvarchar(max) NULL,
        [ArchiveNumber] nvarchar(max) NULL,
        [Category] int NULL,
        [ProvinceId] int NULL,
        [CityId] int NULL,
        [CourtName] nvarchar(max) NULL,
        [PoliceProvinceId] int NULL,
        [PoliceCityId] int NULL,
        [PoliceStation] nvarchar(max) NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_RequestCaseInfos] PRIMARY KEY ([RequestId]),
        CONSTRAINT [FK_RequestCaseInfos_Requests_RequestId] FOREIGN KEY ([RequestId]) REFERENCES [Requests] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_RequestCaseInfos_Provinces_ProvinceId] FOREIGN KEY ([ProvinceId]) REFERENCES [Provinces] ([Id]),
        CONSTRAINT [FK_RequestCaseInfos_Cities_CityId] FOREIGN KEY ([CityId]) REFERENCES [Cities] ([Id])
    );

    CREATE INDEX [IX_RequestCaseInfos_ProvinceId] ON [RequestCaseInfos] ([ProvinceId]);
    CREATE INDEX [IX_RequestCaseInfos_CityId] ON [RequestCaseInfos] ([CityId]);
END

IF OBJECT_ID(N'[RequestParties]', N'U') IS NULL
BEGIN
    CREATE TABLE [RequestParties] (
        [Id] uniqueidentifier NOT NULL,
        [RequestId] uniqueidentifier NOT NULL,
        [Role] int NOT NULL,
        [Type] int NOT NULL,
        [SortOrder] int NOT NULL,
        [FirstName] nvarchar(max) NULL,
        [LastName] nvarchar(max) NULL,
        [CompanyName] nvarchar(max) NULL,
        [NationalCode] nvarchar(max) NULL,
        [LegalId] nvarchar(max) NULL,
        [RegistrationNumber] nvarchar(max) NULL,
        [RegistrationDate] datetime2 NULL,
        [Gender] nvarchar(max) NULL,
        [BirthDate] datetime2 NULL,
        [FatherName] nvarchar(max) NULL,
        [Mobile] nvarchar(max) NULL,
        [ProvinceId] int NULL,
        [CityId] int NULL,
        [Address] nvarchar(max) NULL,
        [RepFirstName] nvarchar(max) NULL,
        [RepLastName] nvarchar(max) NULL,
        [RepNationalCode] nvarchar(max) NULL,
        [RepGender] nvarchar(max) NULL,
        [RepBirthDate] datetime2 NULL,
        [RepFatherName] nvarchar(max) NULL,
        [RepMobile] nvarchar(max) NULL,
        [RepAddress] nvarchar(max) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_RequestParties] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_RequestParties_Requests_RequestId] FOREIGN KEY ([RequestId]) REFERENCES [Requests] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_RequestParties_Provinces_ProvinceId] FOREIGN KEY ([ProvinceId]) REFERENCES [Provinces] ([Id]),
        CONSTRAINT [FK_RequestParties_Cities_CityId] FOREIGN KEY ([CityId]) REFERENCES [Cities] ([Id])
    );

    CREATE INDEX [IX_RequestParties_RequestId_Role_SortOrder] ON [RequestParties] ([RequestId], [Role], [SortOrder]);
    CREATE INDEX [IX_RequestParties_ProvinceId] ON [RequestParties] ([ProvinceId]);
    CREATE INDEX [IX_RequestParties_CityId] ON [RequestParties] ([CityId]);
END

IF OBJECT_ID(N'[RequestClaims]', N'U') IS NULL
BEGIN
    CREATE TABLE [RequestClaims] (
        [Id] uniqueidentifier NOT NULL,
        [RequestId] uniqueidentifier NOT NULL,
        [SortOrder] int NOT NULL,
        [Subject] nvarchar(max) NOT NULL,
        [Description] nvarchar(max) NULL,
        [CostType] int NOT NULL,
        [Amount] bigint NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_RequestClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_RequestClaims_Requests_RequestId] FOREIGN KEY ([RequestId]) REFERENCES [Requests] ([Id]) ON DELETE CASCADE
    );

    CREATE INDEX [IX_RequestClaims_RequestId_SortOrder] ON [RequestClaims] ([RequestId], [SortOrder]);
END

IF COL_LENGTH(N'RequestClaims', N'IsFinancial') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [RequestClaims] ADD [IsFinancial] bit NOT NULL CONSTRAINT [DF_RequestClaims_IsFinancial] DEFAULT 1');
END

IF COL_LENGTH(N'RequestClaims', N'IsProperty') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [RequestClaims] ADD [IsProperty] bit NOT NULL CONSTRAINT [DF_RequestClaims_IsProperty] DEFAULT 0');
END

IF OBJECT_ID(N'[RequestClaimDocuments]', N'U') IS NULL
BEGIN
    CREATE TABLE [RequestClaimDocuments] (
        [Id] uniqueidentifier NOT NULL,
        [ClaimId] uniqueidentifier NOT NULL,
        [SortOrder] int NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_RequestClaimDocuments] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_RequestClaimDocuments_RequestClaims_ClaimId] FOREIGN KEY ([ClaimId]) REFERENCES [RequestClaims] ([Id]) ON DELETE CASCADE
    );

    CREATE INDEX [IX_RequestClaimDocuments_ClaimId_SortOrder] ON [RequestClaimDocuments] ([ClaimId], [SortOrder]);
END

IF OBJECT_ID(N'[ClaimSubjects]', N'U') IS NULL
BEGIN
    CREATE TABLE [ClaimSubjects] (
        [Id] uniqueidentifier NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [IsFinancial] bit NOT NULL,
        [IsProperty] bit NOT NULL,
        [IsActive] bit NOT NULL,
        [SortOrder] int NOT NULL,
        [ForDadkhast] bit NOT NULL CONSTRAINT [DF_ClaimSubjects_ForDadkhast] DEFAULT 1,
        [ForShekvaieh] bit NOT NULL CONSTRAINT [DF_ClaimSubjects_ForShekvaieh] DEFAULT 0,
        [ForLayeh] bit NOT NULL CONSTRAINT [DF_ClaimSubjects_ForLayeh] DEFAULT 0,
        [ForEkharnameh] bit NOT NULL CONSTRAINT [DF_ClaimSubjects_ForEkharnameh] DEFAULT 0,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_ClaimSubjects] PRIMARY KEY ([Id])
    );

    CREATE INDEX [IX_ClaimSubjects_SortOrder] ON [ClaimSubjects] ([SortOrder]);
END

IF COL_LENGTH(N'ClaimSubjects', N'ForDadkhast') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [ClaimSubjects] ADD [ForDadkhast] bit NOT NULL CONSTRAINT [DF_ClaimSubjects_ForDadkhast] DEFAULT 1');
END

IF COL_LENGTH(N'ClaimSubjects', N'ForShekvaieh') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [ClaimSubjects] ADD [ForShekvaieh] bit NOT NULL CONSTRAINT [DF_ClaimSubjects_ForShekvaieh] DEFAULT 0');
END

IF COL_LENGTH(N'ClaimSubjects', N'ForLayeh') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [ClaimSubjects] ADD [ForLayeh] bit NOT NULL CONSTRAINT [DF_ClaimSubjects_ForLayeh] DEFAULT 0');
END

IF COL_LENGTH(N'ClaimSubjects', N'ForEkharnameh') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [ClaimSubjects] ADD [ForEkharnameh] bit NOT NULL CONSTRAINT [DF_ClaimSubjects_ForEkharnameh] DEFAULT 0');
END

IF OBJECT_ID(N'[ClaimSubjectDocuments]', N'U') IS NULL
BEGIN
    CREATE TABLE [ClaimSubjectDocuments] (
        [Id] uniqueidentifier NOT NULL,
        [SubjectId] uniqueidentifier NOT NULL,
        [SortOrder] int NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_ClaimSubjectDocuments] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ClaimSubjectDocuments_ClaimSubjects_SubjectId] FOREIGN KEY ([SubjectId]) REFERENCES [ClaimSubjects] ([Id]) ON DELETE CASCADE
    );

    CREATE INDEX [IX_ClaimSubjectDocuments_SubjectId_SortOrder] ON [ClaimSubjectDocuments] ([SubjectId], [SortOrder]);
END

IF NOT EXISTS (SELECT 1 FROM [ClaimSubjects])
BEGIN
    INSERT INTO [ClaimSubjects] ([Id], [Title], [IsFinancial], [IsProperty], [IsActive], [SortOrder], [CreatedAt]) VALUES
    (NEWID(), N'مطالبه وجه بابت ...', 1, 0, 1, 0, SYSUTCDATETIME()),
    (NEWID(), N'اعسار از پرداخت محكوم به', 1, 0, 1, 1, SYSUTCDATETIME()),
    (NEWID(), N'درخواست صدور اجرائیه نسبت به چك بلامحل', 1, 0, 1, 2, SYSUTCDATETIME()),
    (NEWID(), N'تامین خواسته', 1, 0, 1, 3, SYSUTCDATETIME()),
    (NEWID(), N'تامین دلیل', 1, 0, 1, 4, SYSUTCDATETIME()),
    (NEWID(), N'مطالبه خسارت', 1, 0, 1, 5, SYSUTCDATETIME()),
    (NEWID(), N'اعسار از پرداخت هزینه دادرسی', 1, 0, 1, 6, SYSUTCDATETIME()),
    (NEWID(), N'گواهی حصر وراثت', 1, 0, 1, 7, SYSUTCDATETIME()),
    (NEWID(), N'مطالبه خسارات دادرسی همزمان با خواسته اصلی', 1, 0, 1, 8, SYSUTCDATETIME()),
    (NEWID(), N'مطالبه مهریه', 1, 0, 1, 9, SYSUTCDATETIME()),
    (NEWID(), N'مطالبه نفقه', 1, 0, 1, 10, SYSUTCDATETIME()),
    (NEWID(), N'مطالبه وجه چك', 1, 0, 1, 11, SYSUTCDATETIME()),
    (NEWID(), N'طلاق به درخواست زوجه', 1, 0, 1, 12, SYSUTCDATETIME()),
    (NEWID(), N'دستور موقت', 1, 0, 1, 13, SYSUTCDATETIME()),
    (NEWID(), N'مطالبه خسارت تاخیر تادیه همزمان با خواسته اصلی', 1, 0, 1, 14, SYSUTCDATETIME()),
    (NEWID(), N'مطالبه وجه سفته', 1, 0, 1, 15, SYSUTCDATETIME()),
    (NEWID(), N'سایر دعاوی غیرمالی', 1, 0, 1, 16, SYSUTCDATETIME()),
    (NEWID(), N'مطالبه خسارت تاخیر تادیه', 1, 0, 1, 17, SYSUTCDATETIME()),
    (NEWID(), N'الزام به تنظیم سند رسمی ملك', 0, 1, 1, 18, SYSUTCDATETIME()),
    (NEWID(), N'مطالبه اجرت المثل اموال', 1, 0, 1, 19, SYSUTCDATETIME());
END

IF OBJECT_ID(N'[RequestComplaintSubjects]', N'U') IS NULL
BEGIN
    CREATE TABLE [RequestComplaintSubjects] (
        [Id] uniqueidentifier NOT NULL,
        [RequestId] uniqueidentifier NOT NULL,
        [SortOrder] int NOT NULL,
        [Subject] nvarchar(max) NOT NULL,
        [CrimeDate] datetime2 NULL,
        [ProvinceId] int NULL,
        [CityId] int NULL,
        [Place] nvarchar(max) NULL,
        [FinancialLoss] bigint NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_RequestComplaintSubjects] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_RequestComplaintSubjects_Requests_RequestId] FOREIGN KEY ([RequestId]) REFERENCES [Requests] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_RequestComplaintSubjects_Provinces_ProvinceId] FOREIGN KEY ([ProvinceId]) REFERENCES [Provinces] ([Id]),
        CONSTRAINT [FK_RequestComplaintSubjects_Cities_CityId] FOREIGN KEY ([CityId]) REFERENCES [Cities] ([Id])
    );

    CREATE INDEX [IX_RequestComplaintSubjects_RequestId_SortOrder] ON [RequestComplaintSubjects] ([RequestId], [SortOrder]);
    CREATE INDEX [IX_RequestComplaintSubjects_ProvinceId] ON [RequestComplaintSubjects] ([ProvinceId]);
    CREATE INDEX [IX_RequestComplaintSubjects_CityId] ON [RequestComplaintSubjects] ([CityId]);
END

IF OBJECT_ID(N'[RequestAgents]', N'U') IS NULL
BEGIN
    CREATE TABLE [RequestAgents] (
        [Id] uniqueidentifier NOT NULL,
        [RequestId] uniqueidentifier NOT NULL,
        [Role] int NOT NULL,
        [SortOrder] int NOT NULL,
        [FirstName] nvarchar(max) NULL,
        [LastName] nvarchar(max) NULL,
        [NationalCode] nvarchar(max) NULL,
        [Mobile] nvarchar(max) NULL,
        [LicenseNumber] nvarchar(max) NULL,
        [Relation] nvarchar(max) NULL,
        [ForAllPlaintiffs] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_RequestAgents] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_RequestAgents_Requests_RequestId] FOREIGN KEY ([RequestId]) REFERENCES [Requests] ([Id]) ON DELETE CASCADE
    );

    CREATE INDEX [IX_RequestAgents_RequestId_Role_SortOrder] ON [RequestAgents] ([RequestId], [Role], [SortOrder]);
END

IF OBJECT_ID(N'[RequestAgentPlaintiffs]', N'U') IS NULL
BEGIN
    CREATE TABLE [RequestAgentPlaintiffs] (
        [AgentId] uniqueidentifier NOT NULL,
        [NationalCode] nvarchar(20) NOT NULL,
        CONSTRAINT [PK_RequestAgentPlaintiffs] PRIMARY KEY ([AgentId], [NationalCode]),
        CONSTRAINT [FK_RequestAgentPlaintiffs_RequestAgents_AgentId] FOREIGN KEY ([AgentId]) REFERENCES [RequestAgents] ([Id]) ON DELETE CASCADE
    );
END

IF OBJECT_ID(N'[RequestSignatures]', N'U') IS NULL
BEGIN
    CREATE TABLE [RequestSignatures] (
        [Id] uniqueidentifier NOT NULL,
        [RequestId] uniqueidentifier NOT NULL,
        [PartyId] uniqueidentifier NULL,
        [AgentId] uniqueidentifier NULL,
        [SignerName] nvarchar(200) NOT NULL,
        [SignerRole] nvarchar(50) NOT NULL,
        [SignerRoleLabel] nvarchar(100) NOT NULL,
        [RepresentedNames] nvarchar(max) NULL,
        [SortOrder] int NOT NULL,
        [IsSigned] bit NOT NULL,
        [Code] nvarchar(100) NULL,
        [SignedAt] datetime2 NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_RequestSignatures] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_RequestSignatures_Requests_RequestId] FOREIGN KEY ([RequestId]) REFERENCES [Requests] ([Id]) ON DELETE CASCADE
    );

    CREATE INDEX [IX_RequestSignatures_RequestId_SortOrder] ON [RequestSignatures] ([RequestId], [SortOrder]);
END

IF OBJECT_ID(N'[AdvisorSessions]', N'U') IS NULL
BEGIN
    CREATE TABLE [AdvisorSessions] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [FeeAmount] bigint NOT NULL,
        [IsPaid] bit NOT NULL,
        [PaidAt] datetime2 NULL,
        [Description] nvarchar(max) NULL,
        [AttachmentIdsJson] nvarchar(max) NULL,
        [ConversationJson] nvarchar(max) NULL,
        [RequestId] uniqueidentifier NULL,
        [Kind] nvarchar(32) NULL,
        [Summary] nvarchar(max) NULL,
        [ResultJson] nvarchar(max) NULL,
        [AnalyzedAt] datetime2 NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_AdvisorSessions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AdvisorSessions_Users] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );

    CREATE INDEX [IX_AdvisorSessions_UserId_CreatedAt] ON [AdvisorSessions] ([UserId], [CreatedAt]);
END

IF OBJECT_ID(N'[AdvisorSessions]', N'U') IS NOT NULL
   AND COL_LENGTH(N'AdvisorSessions', N'ConversationJson') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [AdvisorSessions] ADD [ConversationJson] nvarchar(max) NULL');
END

IF COL_LENGTH(N'Users', N'WalletBalance') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [Users] ADD [WalletBalance] bigint NOT NULL CONSTRAINT [DF_Users_WalletBalance] DEFAULT (0)');
END

IF OBJECT_ID(N'[WalletTransactions]', N'U') IS NULL
BEGIN
    CREATE TABLE [WalletTransactions] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [Amount] bigint NOT NULL,
        [BalanceAfter] bigint NOT NULL,
        [Type] nvarchar(32) NOT NULL,
        [Title] nvarchar(300) NOT NULL,
        [ReferenceId] uniqueidentifier NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_WalletTransactions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_WalletTransactions_Users] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );

    CREATE INDEX [IX_WalletTransactions_UserId_CreatedAt] ON [WalletTransactions] ([UserId], [CreatedAt]);
END

IF COL_LENGTH(N'Requests', N'PaymentMethod') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [Requests] ADD [PaymentMethod] nvarchar(16) NULL');
END

IF COL_LENGTH(N'AdvisorSessions', N'PaymentMethod') IS NULL
BEGIN
    EXEC(N'ALTER TABLE [AdvisorSessions] ADD [PaymentMethod] nvarchar(16) NULL');
END

IF OBJECT_ID(N'[AiUsageLogs]', N'U') IS NULL
BEGIN
    CREATE TABLE [AiUsageLogs] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NULL,
        [SessionId] uniqueidentifier NULL,
        [RequestId] uniqueidentifier NULL,
        [Operation] nvarchar(32) NOT NULL,
        [Model] nvarchar(100) NULL,
        [PromptTokens] int NOT NULL,
        [CompletionTokens] int NOT NULL,
        [TotalTokens] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_AiUsageLogs] PRIMARY KEY ([Id])
    );

    CREATE INDEX [IX_AiUsageLogs_CreatedAt] ON [AiUsageLogs] ([CreatedAt]);
    CREATE INDEX [IX_AiUsageLogs_UserId_CreatedAt] ON [AiUsageLogs] ([UserId], [CreatedAt]);
END");

        logger.LogInformation("Database schema is ready.");
    }
}
