BEGIN TRANSACTION;
DROP INDEX [IX_Visits_QrTicketId] ON [Visits];

DROP INDEX [UX_Visit_OneOpenPerBooking] ON [Visits];

DROP INDEX [IX_QrTickets_BookingId] ON [QrTickets];

ALTER TABLE [Visits] ADD [CustomerSubscriptionId] int NULL;

ALTER TABLE [Visits] ADD [CheckedOutByEmployeeId] int NULL;

DECLARE @var nvarchar(max);
SELECT @var = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Visits]') AND [c].[name] = N'SessionOccurrenceId');
IF @var IS NOT NULL EXEC(N'ALTER TABLE [Visits] DROP CONSTRAINT ' + @var + ';');
ALTER TABLE [Visits] ALTER COLUMN [SessionOccurrenceId] int NULL;

DECLARE @var1 nvarchar(max);
SELECT @var1 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Visits]') AND [c].[name] = N'BookingId');
IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [Visits] DROP CONSTRAINT ' + @var1 + ';');
ALTER TABLE [Visits] ALTER COLUMN [BookingId] int NULL;

ALTER TABLE [Visits] ADD [CheckedInByEmployeeId] int NULL;

DECLARE @var2 nvarchar(max);
SELECT @var2 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Venues]') AND [c].[name] = N'OwnerId');
IF @var2 IS NOT NULL EXEC(N'ALTER TABLE [Venues] DROP CONSTRAINT ' + @var2 + ';');
ALTER TABLE [Venues] ALTER COLUMN [OwnerId] int NULL;

ALTER TABLE [Venues] ADD [AverageRating] decimal(3,2) NOT NULL DEFAULT 0.0;

ALTER TABLE [Venues] ADD [ContactPhone] nvarchar(30) NULL;

ALTER TABLE [Venues] ADD [ReviewCount] int NOT NULL DEFAULT 0;

ALTER TABLE [Venues] ADD [WebsiteUrl] nvarchar(500) NULL;

ALTER TABLE [VenuePolicies] ADD [AllowReviews] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [VenuePolicies] ADD [HoldMinutes] int NOT NULL DEFAULT 0;

ALTER TABLE [VenuePolicies] ADD [RequiresPayment] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [VenuePolicies] ADD [ShowPublicOccupancy] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [VenuePolicies] ADD [WaitingListOfferMinutes] int NOT NULL DEFAULT 0;

ALTER TABLE [VenueEmployees] ADD [CanAdjustOccupancy] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [VenueEmployees] ADD [CanConfirmCashPayments] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [VenueEmployees] ADD [CanScanTickets] bit NOT NULL DEFAULT CAST(1 AS bit);

DECLARE @var3 nvarchar(max);
SELECT @var3 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[QrTickets]') AND [c].[name] = N'BookingId');
IF @var3 IS NOT NULL EXEC(N'ALTER TABLE [QrTickets] DROP CONSTRAINT ' + @var3 + ';');
ALTER TABLE [QrTickets] ALTER COLUMN [BookingId] int NULL;

ALTER TABLE [QrTickets] ADD [CustomerSubscriptionId] int NULL;

ALTER TABLE [QrTickets] ADD [TicketType] int NOT NULL DEFAULT 0;

ALTER TABLE [QrTickets] ADD [VenueId] int NULL;


                    UPDATE q
                    SET q.VenueId = b.VenueId
                     FROM QrTickets q
              INNER JOIN Bookings b ON b.Id = q.BookingId;
        

DECLARE @var4 nvarchar(max);
SELECT @var4 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[QrTickets]') AND [c].[name] = N'VenueId');
IF @var4 IS NOT NULL EXEC(N'ALTER TABLE [QrTickets] DROP CONSTRAINT ' + @var4 + ';');
ALTER TABLE [QrTickets] ALTER COLUMN [VenueId] int NOT NULL;

DECLARE @var5 nvarchar(max);
SELECT @var5 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Bookings]') AND [c].[name] = N'CustomerId');
IF @var5 IS NOT NULL EXEC(N'ALTER TABLE [Bookings] DROP CONSTRAINT ' + @var5 + ';');
ALTER TABLE [Bookings] ALTER COLUMN [CustomerId] int NULL;

ALTER TABLE [Bookings] ADD [Source] int NOT NULL DEFAULT 0;

ALTER TABLE [Bookings] ADD [WalkInName] nvarchar(150) NULL;

ALTER TABLE [Bookings] ADD [WalkInPhone] nvarchar(30) NULL;

CREATE TABLE [AuditLogs] (
    [Id] bigint NOT NULL IDENTITY,
    [ActorUserId] int NULL,
    [Action] nvarchar(100) NOT NULL,
    [EntityType] nvarchar(100) NOT NULL,
    [EntityId] nvarchar(100) NULL,
    [VenueId] int NULL,
    [OldValues] nvarchar(max) NULL,
    [NewValues] nvarchar(max) NULL,
    [IpAddress] nvarchar(45) NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_AuditLogs] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_AuditLogs_AspNetUsers_ActorUserId] FOREIGN KEY ([ActorUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_AuditLogs_Venues_VenueId] FOREIGN KEY ([VenueId]) REFERENCES [Venues] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [OccupancyAdjustments] (
    [Id] int NOT NULL IDENTITY,
    [VenueId] int NOT NULL,
    [VisitId] int NULL,
    [AdjustedByUserId] int NOT NULL,
    [Delta] int NOT NULL,
    [PreviousCount] int NOT NULL,
    [NewCount] int NOT NULL,
    [Reason] nvarchar(500) NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [CreatedBy] int NULL,
    [UpdatedAt] datetime2 NULL,
    [UpdatedBy] int NULL,
    CONSTRAINT [PK_OccupancyAdjustments] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_OccupancyAdjustments_AspNetUsers_AdjustedByUserId] FOREIGN KEY ([AdjustedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_OccupancyAdjustments_Venues_VenueId] FOREIGN KEY ([VenueId]) REFERENCES [Venues] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_OccupancyAdjustments_Visits_VisitId] FOREIGN KEY ([VisitId]) REFERENCES [Visits] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [PlatformSettings] (
    [Key] nvarchar(100) NOT NULL,
    [Value] nvarchar(1000) NOT NULL,
    [ValueType] nvarchar(30) NOT NULL,
    [Description] nvarchar(500) NULL,
    [UpdatedByUserId] int NULL,
    [UpdatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_PlatformSettings] PRIMARY KEY ([Key]),
    CONSTRAINT [FK_PlatformSettings_AspNetUsers_UpdatedByUserId] FOREIGN KEY ([UpdatedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [Reviews] (
    [Id] int NOT NULL IDENTITY,
    [VenueId] int NOT NULL,
    [CustomerId] int NOT NULL,
    [VisitId] int NOT NULL,
    [Rating] int NOT NULL,
    [Comment] nvarchar(2000) NULL,
    [Status] int NOT NULL,
    [ModeratedByUserId] int NULL,
    [CreatedAt] datetime2 NOT NULL,
    [CreatedBy] int NULL,
    [UpdatedAt] datetime2 NULL,
    [UpdatedBy] int NULL,
    CONSTRAINT [PK_Reviews] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Review_Rating] CHECK ([Rating] >= 1 AND [Rating] <= 5),
    CONSTRAINT [FK_Reviews_AspNetUsers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Reviews_AspNetUsers_ModeratedByUserId] FOREIGN KEY ([ModeratedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Reviews_Venues_VenueId] FOREIGN KEY ([VenueId]) REFERENCES [Venues] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Reviews_Visits_VisitId] FOREIGN KEY ([VisitId]) REFERENCES [Visits] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [SubscriptionPlans] (
    [Id] int NOT NULL IDENTITY,
    [VenueId] int NOT NULL,
    [VenueOfferingId] int NULL,
    [Name] nvarchar(150) NOT NULL,
    [Description] nvarchar(1000) NULL,
    [PlanType] int NOT NULL,
    [DurationDays] int NULL,
    [TotalUses] int NULL,
    [Price] decimal(18,2) NOT NULL,
    [IsActive] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [CreatedBy] int NULL,
    [UpdatedAt] datetime2 NULL,
    [UpdatedBy] int NULL,
    CONSTRAINT [PK_SubscriptionPlans] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_SubscriptionPlan_Price] CHECK ([Price] >= 0),
    CONSTRAINT [CK_SubscriptionPlan_TypeFields] CHECK (([PlanType] = 0 AND [DurationDays] IS NOT NULL AND [DurationDays] > 0) OR ([PlanType] = 1 AND [TotalUses] IS NOT NULL AND [TotalUses] > 0)),
    CONSTRAINT [FK_SubscriptionPlans_VenueOfferings_VenueOfferingId] FOREIGN KEY ([VenueOfferingId]) REFERENCES [VenueOfferings] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SubscriptionPlans_Venues_VenueId] FOREIGN KEY ([VenueId]) REFERENCES [Venues] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [SupportContactChannels] (
    [Id] int NOT NULL IDENTITY,
    [VenueId] int NULL,
    [ChannelType] int NOT NULL,
    [Url] nvarchar(500) NOT NULL,
    [Purpose] nvarchar(200) NULL,
    [IsActive] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [CreatedBy] int NULL,
    [UpdatedAt] datetime2 NULL,
    [UpdatedBy] int NULL,
    CONSTRAINT [PK_SupportContactChannels] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SupportContactChannels_Venues_VenueId] FOREIGN KEY ([VenueId]) REFERENCES [Venues] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [SupportTickets] (
    [Id] int NOT NULL IDENTITY,
    [TicketCode] nvarchar(30) NOT NULL,
    [VenueId] int NOT NULL,
    [CreatedByUserId] int NOT NULL,
    [Type] int NOT NULL,
    [Subject] nvarchar(200) NOT NULL,
    [RelatedBookingId] int NULL,
    [RoutedTo] int NOT NULL,
    [AssignedToUserId] int NULL,
    [Status] int NOT NULL,
    [ResolvedAt] datetime2 NULL,
    [CreatedAt] datetime2 NOT NULL,
    [CreatedBy] int NULL,
    [UpdatedAt] datetime2 NULL,
    [UpdatedBy] int NULL,
    CONSTRAINT [PK_SupportTickets] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SupportTickets_AspNetUsers_AssignedToUserId] FOREIGN KEY ([AssignedToUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SupportTickets_AspNetUsers_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SupportTickets_Bookings_RelatedBookingId] FOREIGN KEY ([RelatedBookingId]) REFERENCES [Bookings] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SupportTickets_Venues_VenueId] FOREIGN KEY ([VenueId]) REFERENCES [Venues] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [VenueExternalBookingLinks] (
    [Id] int NOT NULL IDENTITY,
    [VenueId] int NOT NULL,
    [Url] nvarchar(500) NOT NULL,
    [Label] nvarchar(100) NULL,
    [IsVerified] bit NOT NULL,
    [VerifiedByUserId] int NULL,
    [VerifiedAt] datetime2 NULL,
    [IsActive] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [CreatedBy] int NULL,
    [UpdatedAt] datetime2 NULL,
    [UpdatedBy] int NULL,
    CONSTRAINT [PK_VenueExternalBookingLinks] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_VenueExternalBookingLinks_AspNetUsers_VerifiedByUserId] FOREIGN KEY ([VerifiedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_VenueExternalBookingLinks_Venues_VenueId] FOREIGN KEY ([VenueId]) REFERENCES [Venues] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [VenueOperatingHours] (
    [Id] int NOT NULL IDENTITY,
    [VenueId] int NOT NULL,
    [DayOfWeek] int NOT NULL,
    [OpenTime] time NOT NULL,
    [CloseTime] time NOT NULL,
    [IsClosed] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [CreatedBy] int NULL,
    [UpdatedAt] datetime2 NULL,
    [UpdatedBy] int NULL,
    CONSTRAINT [PK_VenueOperatingHours] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_VenueOperatingHours_Venues_VenueId] FOREIGN KEY ([VenueId]) REFERENCES [Venues] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [VenuePartnerships] (
    [Id] int NOT NULL IDENTITY,
    [VenueId] int NOT NULL,
    [Status] int NOT NULL,
    [CommissionPercent] decimal(5,2) NOT NULL,
    [ServiceFee] decimal(18,2) NOT NULL,
    [AgreementStartDate] date NULL,
    [AgreementEndDate] date NULL,
    [Notes] nvarchar(1000) NULL,
    [ManagedByUserId] int NULL,
    [CreatedAt] datetime2 NOT NULL,
    [CreatedBy] int NULL,
    [UpdatedAt] datetime2 NULL,
    [UpdatedBy] int NULL,
    CONSTRAINT [PK_VenuePartnerships] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_VenuePartnership_Commission] CHECK ([CommissionPercent] >= 0 AND [CommissionPercent] <= 100),
    CONSTRAINT [FK_VenuePartnerships_AspNetUsers_ManagedByUserId] FOREIGN KEY ([ManagedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_VenuePartnerships_Venues_VenueId] FOREIGN KEY ([VenueId]) REFERENCES [Venues] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [WaitingListEntries] (
    [Id] int NOT NULL IDENTITY,
    [VenueId] int NOT NULL,
    [SessionOccurrenceId] int NOT NULL,
    [CustomerId] int NOT NULL,
    [PartySize] int NOT NULL,
    [Status] int NOT NULL,
    [HeldBookingId] int NULL,
    [NotifiedAt] datetime2 NULL,
    [OfferExpiresAt] datetime2 NULL,
    [RowVersion] rowversion NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [CreatedBy] int NULL,
    [UpdatedAt] datetime2 NULL,
    [UpdatedBy] int NULL,
    CONSTRAINT [PK_WaitingListEntries] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_WaitingList_PartySize] CHECK ([PartySize] > 0),
    CONSTRAINT [FK_WaitingListEntries_AspNetUsers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_WaitingListEntries_Bookings_HeldBookingId] FOREIGN KEY ([HeldBookingId]) REFERENCES [Bookings] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_WaitingListEntries_SessionOccurrences_SessionOccurrenceId] FOREIGN KEY ([SessionOccurrenceId]) REFERENCES [SessionOccurrences] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_WaitingListEntries_Venues_VenueId] FOREIGN KEY ([VenueId]) REFERENCES [Venues] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [ReviewReports] (
    [Id] int NOT NULL IDENTITY,
    [ReviewId] int NOT NULL,
    [ReporterId] int NOT NULL,
    [Reason] nvarchar(100) NOT NULL,
    [Details] nvarchar(1000) NULL,
    [Status] int NOT NULL,
    [ResolvedByUserId] int NULL,
    [ResolutionNote] nvarchar(1000) NULL,
    [ResolvedAt] datetime2 NULL,
    [CreatedAt] datetime2 NOT NULL,
    [CreatedBy] int NULL,
    [UpdatedAt] datetime2 NULL,
    [UpdatedBy] int NULL,
    CONSTRAINT [PK_ReviewReports] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ReviewReports_AspNetUsers_ReporterId] FOREIGN KEY ([ReporterId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ReviewReports_AspNetUsers_ResolvedByUserId] FOREIGN KEY ([ResolvedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ReviewReports_Reviews_ReviewId] FOREIGN KEY ([ReviewId]) REFERENCES [Reviews] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [CustomerSubscriptions] (
    [Id] int NOT NULL IDENTITY,
    [PlanId] int NOT NULL,
    [CustomerId] int NOT NULL,
    [VenueId] int NOT NULL,
    [Status] int NOT NULL,
    [StartsAt] datetime2 NULL,
    [ExpiresAt] datetime2 NULL,
    [RemainingUses] int NULL,
    [PricePaid] decimal(18,2) NOT NULL,
    [CancelledAt] datetime2 NULL,
    [RowVersion] rowversion NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [CreatedBy] int NULL,
    [UpdatedAt] datetime2 NULL,
    [UpdatedBy] int NULL,
    CONSTRAINT [PK_CustomerSubscriptions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_CustomerSubscriptions_AspNetUsers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_CustomerSubscriptions_SubscriptionPlans_PlanId] FOREIGN KEY ([PlanId]) REFERENCES [SubscriptionPlans] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_CustomerSubscriptions_Venues_VenueId] FOREIGN KEY ([VenueId]) REFERENCES [Venues] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [SupportMessages] (
    [Id] int NOT NULL IDENTITY,
    [TicketId] int NOT NULL,
    [SenderUserId] int NOT NULL,
    [Body] nvarchar(4000) NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [CreatedBy] int NULL,
    [UpdatedAt] datetime2 NULL,
    [UpdatedBy] int NULL,
    CONSTRAINT [PK_SupportMessages] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SupportMessages_AspNetUsers_SenderUserId] FOREIGN KEY ([SenderUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SupportMessages_SupportTickets_TicketId] FOREIGN KEY ([TicketId]) REFERENCES [SupportTickets] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [PaymentTransactions] (
    [Id] int NOT NULL IDENTITY,
    [PaymentCode] nvarchar(40) NOT NULL,
    [CustomerId] int NULL,
    [VenueId] int NOT NULL,
    [BookingId] int NULL,
    [CustomerSubscriptionId] int NULL,
    [Amount] decimal(18,2) NOT NULL,
    [Currency] nvarchar(3) NOT NULL,
    [Method] int NOT NULL,
    [Status] int NOT NULL,
    [ExternalReference] nvarchar(100) NULL,
    [ConfirmedByUserId] int NULL,
    [PaidAt] datetime2 NULL,
    [RowVersion] rowversion NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [CreatedBy] int NULL,
    [UpdatedAt] datetime2 NULL,
    [UpdatedBy] int NULL,
    CONSTRAINT [PK_PaymentTransactions] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Payment_OneTarget] CHECK (([BookingId] IS NOT NULL AND [CustomerSubscriptionId] IS NULL) OR ([BookingId] IS NULL AND [CustomerSubscriptionId] IS NOT NULL)),
    CONSTRAINT [FK_PaymentTransactions_AspNetUsers_ConfirmedByUserId] FOREIGN KEY ([ConfirmedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_PaymentTransactions_AspNetUsers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_PaymentTransactions_Bookings_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [Bookings] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_PaymentTransactions_CustomerSubscriptions_CustomerSubscriptionId] FOREIGN KEY ([CustomerSubscriptionId]) REFERENCES [CustomerSubscriptions] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_PaymentTransactions_Venues_VenueId] FOREIGN KEY ([VenueId]) REFERENCES [Venues] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [SupportAttachments] (
    [Id] int NOT NULL IDENTITY,
    [TicketId] int NOT NULL,
    [MessageId] int NULL,
    [FileName] nvarchar(255) NOT NULL,
    [StoragePath] nvarchar(500) NOT NULL,
    [ContentType] nvarchar(100) NOT NULL,
    [SizeBytes] bigint NOT NULL,
    [UploadedByUserId] int NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [CreatedBy] int NULL,
    [UpdatedAt] datetime2 NULL,
    [UpdatedBy] int NULL,
    CONSTRAINT [PK_SupportAttachments] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SupportAttachments_AspNetUsers_UploadedByUserId] FOREIGN KEY ([UploadedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SupportAttachments_SupportMessages_MessageId] FOREIGN KEY ([MessageId]) REFERENCES [SupportMessages] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SupportAttachments_SupportTickets_TicketId] FOREIGN KEY ([TicketId]) REFERENCES [SupportTickets] ([Id]) ON DELETE NO ACTION
);

CREATE INDEX [IX_Visits_BookingId] ON [Visits] ([BookingId]);

CREATE INDEX [IX_Visits_CheckedInByEmployeeId] ON [Visits] ([CheckedInByEmployeeId]);

CREATE INDEX [IX_Visits_CheckedOutByEmployeeId] ON [Visits] ([CheckedOutByEmployeeId]);

CREATE INDEX [IX_Visits_CustomerSubscriptionId] ON [Visits] ([CustomerSubscriptionId]);

CREATE UNIQUE INDEX [UX_Visit_OneOpenPerTicket] ON [Visits] ([QrTicketId]) WHERE [Status] = 0;

ALTER TABLE [Visits] ADD CONSTRAINT [CK_Visit_HasSource] CHECK ([BookingId] IS NOT NULL OR [CustomerSubscriptionId] IS NOT NULL);

CREATE INDEX [IX_Venues_City_Status] ON [Venues] ([City], [Status]);

CREATE UNIQUE INDEX [IX_QrTickets_BookingId] ON [QrTickets] ([BookingId]) WHERE [BookingId] IS NOT NULL;

CREATE UNIQUE INDEX [IX_QrTickets_CustomerSubscriptionId] ON [QrTickets] ([CustomerSubscriptionId]) WHERE [CustomerSubscriptionId] IS NOT NULL;

CREATE INDEX [IX_QrTickets_VenueId] ON [QrTickets] ([VenueId]);

ALTER TABLE [QrTickets] ADD CONSTRAINT [CK_QrTicket_OneSource] CHECK (([TicketType] = 1 AND [CustomerSubscriptionId] IS NOT NULL AND [BookingId] IS NULL) OR ([TicketType] <> 1 AND [BookingId] IS NOT NULL AND [CustomerSubscriptionId] IS NULL));

CREATE INDEX [IX_OccupancyRecords_VisitId] ON [OccupancyRecords] ([VisitId]);

ALTER TABLE [Bookings] ADD CONSTRAINT [CK_Booking_CustomerOrWalkIn] CHECK ([CustomerId] IS NOT NULL OR [Source] = 1);

CREATE INDEX [IX_AuditLogs_Action] ON [AuditLogs] ([Action]);

CREATE INDEX [IX_AuditLogs_ActorUserId_CreatedAt] ON [AuditLogs] ([ActorUserId], [CreatedAt]);

CREATE INDEX [IX_AuditLogs_CreatedAt] ON [AuditLogs] ([CreatedAt]);

CREATE INDEX [IX_AuditLogs_EntityType_EntityId] ON [AuditLogs] ([EntityType], [EntityId]);

CREATE INDEX [IX_AuditLogs_VenueId_CreatedAt] ON [AuditLogs] ([VenueId], [CreatedAt]);

CREATE INDEX [IX_CustomerSubscriptions_CustomerId_VenueId_Status] ON [CustomerSubscriptions] ([CustomerId], [VenueId], [Status]);

CREATE INDEX [IX_CustomerSubscriptions_PlanId] ON [CustomerSubscriptions] ([PlanId]);

CREATE INDEX [IX_CustomerSubscriptions_VenueId] ON [CustomerSubscriptions] ([VenueId]);

CREATE INDEX [IX_OccupancyAdjustments_AdjustedByUserId] ON [OccupancyAdjustments] ([AdjustedByUserId]);

CREATE INDEX [IX_OccupancyAdjustments_VenueId_CreatedAt] ON [OccupancyAdjustments] ([VenueId], [CreatedAt]);

CREATE INDEX [IX_OccupancyAdjustments_VisitId] ON [OccupancyAdjustments] ([VisitId]);

CREATE INDEX [IX_PaymentTransactions_BookingId] ON [PaymentTransactions] ([BookingId]);

CREATE INDEX [IX_PaymentTransactions_ConfirmedByUserId] ON [PaymentTransactions] ([ConfirmedByUserId]);

CREATE INDEX [IX_PaymentTransactions_CustomerId] ON [PaymentTransactions] ([CustomerId]);

CREATE INDEX [IX_PaymentTransactions_CustomerSubscriptionId] ON [PaymentTransactions] ([CustomerSubscriptionId]);

CREATE UNIQUE INDEX [IX_PaymentTransactions_PaymentCode] ON [PaymentTransactions] ([PaymentCode]);

CREATE INDEX [IX_PaymentTransactions_VenueId_Status_PaidAt] ON [PaymentTransactions] ([VenueId], [Status], [PaidAt]);

CREATE INDEX [IX_PlatformSettings_UpdatedByUserId] ON [PlatformSettings] ([UpdatedByUserId]);

CREATE INDEX [IX_ReviewReports_ReporterId] ON [ReviewReports] ([ReporterId]);

CREATE INDEX [IX_ReviewReports_ResolvedByUserId] ON [ReviewReports] ([ResolvedByUserId]);

CREATE UNIQUE INDEX [IX_ReviewReports_ReviewId_ReporterId] ON [ReviewReports] ([ReviewId], [ReporterId]);

CREATE INDEX [IX_ReviewReports_Status] ON [ReviewReports] ([Status]);

CREATE INDEX [IX_Reviews_ModeratedByUserId] ON [Reviews] ([ModeratedByUserId]);

CREATE INDEX [IX_Reviews_VenueId_Status] ON [Reviews] ([VenueId], [Status]);

CREATE UNIQUE INDEX [IX_Reviews_VisitId] ON [Reviews] ([VisitId]);

CREATE UNIQUE INDEX [UX_Review_OneActivePerCustomerVenue] ON [Reviews] ([CustomerId], [VenueId]) WHERE [Status] <> 2;

CREATE INDEX [IX_SubscriptionPlans_VenueId_IsActive] ON [SubscriptionPlans] ([VenueId], [IsActive]);

CREATE INDEX [IX_SubscriptionPlans_VenueOfferingId] ON [SubscriptionPlans] ([VenueOfferingId]);

CREATE INDEX [IX_SupportAttachments_MessageId] ON [SupportAttachments] ([MessageId]);

CREATE INDEX [IX_SupportAttachments_TicketId] ON [SupportAttachments] ([TicketId]);

CREATE INDEX [IX_SupportAttachments_UploadedByUserId] ON [SupportAttachments] ([UploadedByUserId]);

CREATE INDEX [IX_SupportContactChannels_VenueId_IsActive] ON [SupportContactChannels] ([VenueId], [IsActive]);

CREATE INDEX [IX_SupportMessages_SenderUserId] ON [SupportMessages] ([SenderUserId]);

CREATE INDEX [IX_SupportMessages_TicketId_CreatedAt] ON [SupportMessages] ([TicketId], [CreatedAt]);

CREATE INDEX [IX_SupportTickets_AssignedToUserId] ON [SupportTickets] ([AssignedToUserId]);

CREATE INDEX [IX_SupportTickets_CreatedByUserId] ON [SupportTickets] ([CreatedByUserId]);

CREATE INDEX [IX_SupportTickets_RelatedBookingId] ON [SupportTickets] ([RelatedBookingId]);

CREATE INDEX [IX_SupportTickets_RoutedTo_Status] ON [SupportTickets] ([RoutedTo], [Status]);

CREATE UNIQUE INDEX [IX_SupportTickets_TicketCode] ON [SupportTickets] ([TicketCode]);

CREATE INDEX [IX_SupportTickets_VenueId_Status] ON [SupportTickets] ([VenueId], [Status]);

CREATE INDEX [IX_VenueExternalBookingLinks_VenueId_IsActive] ON [VenueExternalBookingLinks] ([VenueId], [IsActive]);

CREATE INDEX [IX_VenueExternalBookingLinks_VerifiedByUserId] ON [VenueExternalBookingLinks] ([VerifiedByUserId]);

CREATE UNIQUE INDEX [IX_VenueOperatingHours_VenueId_DayOfWeek] ON [VenueOperatingHours] ([VenueId], [DayOfWeek]);

CREATE INDEX [IX_VenuePartnerships_ManagedByUserId] ON [VenuePartnerships] ([ManagedByUserId]);

CREATE UNIQUE INDEX [IX_VenuePartnerships_VenueId] ON [VenuePartnerships] ([VenueId]);

CREATE INDEX [IX_WaitingListEntries_CustomerId] ON [WaitingListEntries] ([CustomerId]);

CREATE INDEX [IX_WaitingListEntries_HeldBookingId] ON [WaitingListEntries] ([HeldBookingId]);

CREATE INDEX [IX_WaitingListEntries_SessionOccurrenceId_Status_CreatedAt] ON [WaitingListEntries] ([SessionOccurrenceId], [Status], [CreatedAt]);

CREATE INDEX [IX_WaitingListEntries_VenueId] ON [WaitingListEntries] ([VenueId]);

CREATE UNIQUE INDEX [UX_WaitingList_OneActivePerCustomer] ON [WaitingListEntries] ([SessionOccurrenceId], [CustomerId]) WHERE [Status] IN (0, 1);

ALTER TABLE [OccupancyRecords] ADD CONSTRAINT [FK_OccupancyRecords_Visits_VisitId] FOREIGN KEY ([VisitId]) REFERENCES [Visits] ([Id]) ON DELETE NO ACTION;

ALTER TABLE [QrTickets] ADD CONSTRAINT [FK_QrTickets_CustomerSubscriptions_CustomerSubscriptionId] FOREIGN KEY ([CustomerSubscriptionId]) REFERENCES [CustomerSubscriptions] ([Id]) ON DELETE NO ACTION;

ALTER TABLE [QrTickets] ADD CONSTRAINT [FK_QrTickets_Venues_VenueId] FOREIGN KEY ([VenueId]) REFERENCES [Venues] ([Id]) ON DELETE NO ACTION;

ALTER TABLE [Visits] ADD CONSTRAINT [FK_Visits_CustomerSubscriptions_CustomerSubscriptionId] FOREIGN KEY ([CustomerSubscriptionId]) REFERENCES [CustomerSubscriptions] ([Id]) ON DELETE NO ACTION;

ALTER TABLE [Visits] ADD CONSTRAINT [FK_Visits_VenueEmployees_CheckedInByEmployeeId] FOREIGN KEY ([CheckedInByEmployeeId]) REFERENCES [VenueEmployees] ([Id]) ON DELETE NO ACTION;

ALTER TABLE [Visits] ADD CONSTRAINT [FK_Visits_VenueEmployees_CheckedOutByEmployeeId] FOREIGN KEY ([CheckedOutByEmployeeId]) REFERENCES [VenueEmployees] ([Id]) ON DELETE NO ACTION;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261204152714_AddV2Features', N'10.0.14');

COMMIT;
GO

