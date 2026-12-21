-- Plaza unit inventory, tenants, leases, rent charges, payments, and security deposits.
-- Safe to re-run (idempotent).

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
GO

IF OBJECT_ID(N'dbo.PlazaUnits', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PlazaUnits
    (
        Id INT IDENTITY(1, 1) NOT NULL,
        UnitCode NVARCHAR(40) NOT NULL,
        PropertyZone NVARCHAR(50) NULL,
        Floor NVARCHAR(20) NULL,
        Block NVARCHAR(50) NULL,
        UnitNo NVARCHAR(50) NOT NULL,
        UnitType NVARCHAR(20) NOT NULL CONSTRAINT DF_PlazaUnits_UnitType DEFAULT (N'Shop'),
        AreaSqFt DECIMAL(12, 2) NULL,
        Status NVARCHAR(30) NOT NULL CONSTRAINT DF_PlazaUnits_Status DEFAULT (N'Vacant'),
        OwnerName NVARCHAR(150) NULL,
        OwnerContact NVARCHAR(50) NULL,
        Notes NVARCHAR(500) NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_PlazaUnits_IsActive DEFAULT (1),
        CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_PlazaUnits_CreatedAt DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT PK_PlazaUnits PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT UQ_PlazaUnits_UnitCode UNIQUE (UnitCode),
        CONSTRAINT CK_PlazaUnits_UnitCode_NotBlank CHECK (LEN(LTRIM(RTRIM(UnitCode))) > 0),
        CONSTRAINT CK_PlazaUnits_UnitNo_NotBlank CHECK (LEN(LTRIM(RTRIM(UnitNo))) > 0),
        CONSTRAINT CK_PlazaUnits_Status CHECK (Status IN (N'Vacant', N'Rented', N'Sold', N'UnderConstruction', N'Reserved'))
    );

    CREATE INDEX IX_PlazaUnits_Status ON dbo.PlazaUnits (Status, PropertyZone, UnitNo);
END
GO

IF OBJECT_ID(N'dbo.PlazaTenants', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PlazaTenants
    (
        Id INT IDENTITY(1, 1) NOT NULL,
        TenantCode NVARCHAR(40) NOT NULL,
        Kind NVARCHAR(20) NOT NULL CONSTRAINT DF_PlazaTenants_Kind DEFAULT (N'Person'),
        DisplayName NVARCHAR(150) NOT NULL,
        BusinessName NVARCHAR(150) NULL,
        ContactName NVARCHAR(150) NULL,
        IdentityNo NVARCHAR(50) NULL,
        Email NVARCHAR(256) NULL,
        Mobile NVARCHAR(30) NULL,
        ResidentId INT NULL,
        Notes NVARCHAR(500) NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_PlazaTenants_IsActive DEFAULT (1),
        CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_PlazaTenants_CreatedAt DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT PK_PlazaTenants PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT UQ_PlazaTenants_TenantCode UNIQUE (TenantCode),
        CONSTRAINT FK_PlazaTenants_Residents FOREIGN KEY (ResidentId) REFERENCES dbo.Residents (uid),
        CONSTRAINT CK_PlazaTenants_Kind CHECK (Kind IN (N'Person', N'Business')),
        CONSTRAINT CK_PlazaTenants_DisplayName_NotBlank CHECK (LEN(LTRIM(RTRIM(DisplayName))) > 0)
    );

    CREATE INDEX IX_PlazaTenants_ResidentId ON dbo.PlazaTenants (ResidentId);
END
GO

IF OBJECT_ID(N'dbo.PlazaLeases', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PlazaLeases
    (
        Id INT IDENTITY(1, 1) NOT NULL,
        UnitId INT NOT NULL,
        TenantId INT NOT NULL,
        StartDate DATE NOT NULL,
        EndDate DATE NULL,
        MonthlyRent DECIMAL(12, 2) NOT NULL,
        DueDay INT NOT NULL CONSTRAINT DF_PlazaLeases_DueDay DEFAULT (10),
        SecurityDepositAmount DECIMAL(12, 2) NOT NULL,
        Status NVARCHAR(20) NOT NULL CONSTRAINT DF_PlazaLeases_Status DEFAULT (N'Active'),
        Notes NVARCHAR(500) NULL,
        CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_PlazaLeases_CreatedAt DEFAULT (SYSUTCDATETIME()),
        EndedAt DATETIME2(0) NULL,
        CONSTRAINT PK_PlazaLeases PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT FK_PlazaLeases_Units FOREIGN KEY (UnitId) REFERENCES dbo.PlazaUnits (Id),
        CONSTRAINT FK_PlazaLeases_Tenants FOREIGN KEY (TenantId) REFERENCES dbo.PlazaTenants (Id),
        CONSTRAINT CK_PlazaLeases_Rent CHECK (MonthlyRent >= 0),
        CONSTRAINT CK_PlazaLeases_Deposit CHECK (SecurityDepositAmount >= 0),
        CONSTRAINT CK_PlazaLeases_DueDay CHECK (DueDay >= 1 AND DueDay <= 28),
        CONSTRAINT CK_PlazaLeases_Dates CHECK (EndDate IS NULL OR EndDate >= StartDate),
        CONSTRAINT CK_PlazaLeases_Status CHECK (Status IN (N'Active', N'Ended'))
    );

    CREATE UNIQUE INDEX UX_PlazaLeases_ActiveUnit
        ON dbo.PlazaLeases (UnitId)
        WHERE Status = N'Active';
    CREATE INDEX IX_PlazaLeases_TenantId ON dbo.PlazaLeases (TenantId, Status);
END
GO

IF OBJECT_ID(N'dbo.RentCharges', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.RentCharges
    (
        Id INT IDENTITY(1, 1) NOT NULL,
        LeaseId INT NOT NULL,
        UnitId INT NOT NULL,
        TenantId INT NOT NULL,
        ChargeMonth DATE NOT NULL,
        ReferenceNo NVARCHAR(40) NOT NULL,
        RentAmount DECIMAL(12, 2) NOT NULL,
        LateFee DECIMAL(12, 2) NOT NULL CONSTRAINT DF_RentCharges_LateFee DEFAULT (0),
        TotalDue DECIMAL(12, 2) NOT NULL,
        AmountPaid DECIMAL(12, 2) NOT NULL CONSTRAINT DF_RentCharges_AmountPaid DEFAULT (0),
        Balance DECIMAL(12, 2) NOT NULL,
        DueDate DATE NOT NULL,
        Status NVARCHAR(20) NOT NULL CONSTRAINT DF_RentCharges_Status DEFAULT (N'Unpaid'),
        CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_RentCharges_CreatedAt DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT PK_RentCharges PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT UQ_RentCharges_LeaseMonth UNIQUE (LeaseId, ChargeMonth),
        CONSTRAINT UQ_RentCharges_ReferenceNo UNIQUE (ReferenceNo),
        CONSTRAINT FK_RentCharges_Leases FOREIGN KEY (LeaseId) REFERENCES dbo.PlazaLeases (Id),
        CONSTRAINT FK_RentCharges_Units FOREIGN KEY (UnitId) REFERENCES dbo.PlazaUnits (Id),
        CONSTRAINT FK_RentCharges_Tenants FOREIGN KEY (TenantId) REFERENCES dbo.PlazaTenants (Id),
        CONSTRAINT CK_RentCharges_Status CHECK (Status IN (N'Unpaid', N'Partial', N'Paid'))
    );

    CREATE INDEX IX_RentCharges_TenantStatus ON dbo.RentCharges (TenantId, Status, ChargeMonth);
END
GO

IF OBJECT_ID(N'dbo.RentPayments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.RentPayments
    (
        Id INT IDENTITY(1, 1) NOT NULL,
        ChargeId INT NOT NULL,
        TenantId INT NOT NULL,
        ReceiptNo NVARCHAR(40) NOT NULL,
        Amount DECIMAL(12, 2) NOT NULL,
        PaidAt DATE NOT NULL,
        PaymentMethod NVARCHAR(30) NOT NULL,
        Remarks NVARCHAR(300) NULL,
        CollectedBy NVARCHAR(150) NULL,
        CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_RentPayments_CreatedAt DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT PK_RentPayments PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT FK_RentPayments_Charges FOREIGN KEY (ChargeId) REFERENCES dbo.RentCharges (Id),
        CONSTRAINT FK_RentPayments_Tenants FOREIGN KEY (TenantId) REFERENCES dbo.PlazaTenants (Id),
        CONSTRAINT CK_RentPayments_Amount CHECK (Amount > 0)
    );

    CREATE INDEX IX_RentPayments_ReceiptNo ON dbo.RentPayments (ReceiptNo);
    CREATE INDEX IX_RentPayments_TenantId ON dbo.RentPayments (TenantId, PaidAt DESC);
END
GO

IF OBJECT_ID(N'dbo.SecurityDepositEntries', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SecurityDepositEntries
    (
        Id INT IDENTITY(1, 1) NOT NULL,
        LeaseId INT NOT NULL,
        EntryType NVARCHAR(20) NOT NULL,
        Amount DECIMAL(12, 2) NOT NULL,
        EntryDate DATE NOT NULL,
        PaymentMethod NVARCHAR(30) NULL,
        Remarks NVARCHAR(300) NULL,
        RecordedBy NVARCHAR(150) NULL,
        CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_SecurityDepositEntries_CreatedAt DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT PK_SecurityDepositEntries PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT FK_SecurityDepositEntries_Leases FOREIGN KEY (LeaseId) REFERENCES dbo.PlazaLeases (Id),
        CONSTRAINT CK_SecurityDepositEntries_Type CHECK (EntryType IN (N'Received', N'Refunded')),
        CONSTRAINT CK_SecurityDepositEntries_Amount CHECK (Amount > 0)
    );

    CREATE INDEX IX_SecurityDepositEntries_LeaseId ON dbo.SecurityDepositEntries (LeaseId, EntryDate);
END
GO

PRINT 'Plaza rent management tables checked.';
GO
