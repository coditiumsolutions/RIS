-- Society notifications and resident gate-pass requests.
-- Safe to re-run (idempotent).

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
GO

IF OBJECT_ID(N'dbo.PortalNotifications', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PortalNotifications
    (
        uid INT IDENTITY(1, 1) NOT NULL,
        Title NVARCHAR(200) NOT NULL,
        Body NVARCHAR(4000) NOT NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_PortalNotifications_IsActive DEFAULT (1),
        PublishedAtUtc DATETIME2(0) NOT NULL CONSTRAINT DF_PortalNotifications_PublishedAtUtc DEFAULT (SYSUTCDATETIME()),
        ExpiresAtUtc DATETIME2(0) NULL,
        CreatedAtUtc DATETIME2(0) NOT NULL CONSTRAINT DF_PortalNotifications_CreatedAtUtc DEFAULT (SYSUTCDATETIME()),
        CreatedBy NVARCHAR(150) NULL,
        CONSTRAINT PK_PortalNotifications PRIMARY KEY CLUSTERED (uid),
        CONSTRAINT CK_PortalNotifications_Title_NotBlank CHECK (LEN(LTRIM(RTRIM(Title))) > 0),
        CONSTRAINT CK_PortalNotifications_Body_NotBlank CHECK (LEN(LTRIM(RTRIM(Body))) > 0)
    );

    CREATE INDEX IX_PortalNotifications_Published
        ON dbo.PortalNotifications (IsActive, PublishedAtUtc DESC);
END
GO

IF OBJECT_ID(N'dbo.GatePassRequests', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.GatePassRequests
    (
        uid INT IDENTITY(1, 1) NOT NULL,
        ResidentId INT NOT NULL,
        Purpose NVARCHAR(500) NOT NULL,
        VehicleRegistrationNo NVARCHAR(50) NULL,
        ValidFromDate DATE NOT NULL,
        ValidToDate DATE NOT NULL,
        NumberOfPersons INT NOT NULL CONSTRAINT DF_GatePassRequests_NumberOfPersons DEFAULT (1),
        Status NVARCHAR(20) NOT NULL CONSTRAINT DF_GatePassRequests_Status DEFAULT (N'Pending'),
        ResidentNotes NVARCHAR(1000) NULL,
        StaffNotes NVARCHAR(1000) NULL,
        DeclineReason NVARCHAR(500) NULL,
        PassCode NVARCHAR(30) NULL,
        CreatedAtUtc DATETIME2(0) NOT NULL CONSTRAINT DF_GatePassRequests_CreatedAtUtc DEFAULT (SYSUTCDATETIME()),
        UpdatedAtUtc DATETIME2(0) NOT NULL CONSTRAINT DF_GatePassRequests_UpdatedAtUtc DEFAULT (SYSUTCDATETIME()),
        ReviewedAtUtc DATETIME2(0) NULL,
        ReviewedBy NVARCHAR(150) NULL,
        CreatedBy NVARCHAR(150) NULL,
        CONSTRAINT PK_GatePassRequests PRIMARY KEY CLUSTERED (uid),
        CONSTRAINT FK_GatePassRequests_Residents FOREIGN KEY (ResidentId)
            REFERENCES dbo.Residents (uid) ON DELETE CASCADE,
        CONSTRAINT CK_GatePassRequests_Purpose_NotBlank CHECK (LEN(LTRIM(RTRIM(Purpose))) > 0),
        CONSTRAINT CK_GatePassRequests_Persons CHECK (NumberOfPersons >= 1 AND NumberOfPersons <= 50),
        CONSTRAINT CK_GatePassRequests_Dates CHECK (ValidToDate >= ValidFromDate),
        CONSTRAINT CK_GatePassRequests_Status CHECK (Status IN (N'Pending', N'Approved', N'Declined', N'Cancelled', N'Expired'))
    );

    CREATE INDEX IX_GatePassRequests_ResidentId ON dbo.GatePassRequests (ResidentId, CreatedAtUtc DESC);
    CREATE INDEX IX_GatePassRequests_Status ON dbo.GatePassRequests ([Status], ValidFromDate);
END
GO

PRINT 'PortalNotifications and GatePassRequests checked.';
GO
