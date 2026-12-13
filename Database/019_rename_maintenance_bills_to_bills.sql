-- Rename MaintenanceBills -> Bills (or create Bills), and add simple billing columns.
-- Safe to re-run (idempotent).

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
GO

IF OBJECT_ID(N'dbo.Bills', N'U') IS NULL AND OBJECT_ID(N'dbo.MaintenanceBills', N'U') IS NOT NULL
BEGIN
    EXEC sp_rename N'dbo.MaintenanceBills', N'Bills';
END
GO

IF OBJECT_ID(N'dbo.Bills', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Bills
    (
        Id INT IDENTITY(1, 1) NOT NULL,
        ResidentId INT NOT NULL,
        ResidentNo NVARCHAR(50) NULL,
        BillMonth DATE NOT NULL,
        BillingYear INT NOT NULL,
        BillingMonthNumber INT NOT NULL,
        BillName NVARCHAR(50) NOT NULL CONSTRAINT DF_Bills_BillName DEFAULT (N'Maintenance'),
        DueBillId INT NULL,
        ReferenceNo NVARCHAR(80) NOT NULL,
        IssueDate DATE NOT NULL,
        DueDate DATE NOT NULL,
        Amount DECIMAL(12, 2) NOT NULL,
        Arrears DECIMAL(12, 2) NOT NULL CONSTRAINT DF_Bills_Arrears DEFAULT (0),
        LateCharge DECIMAL(12, 2) NOT NULL CONSTRAINT DF_Bills_LateCharge DEFAULT (0),
        TotalWithinDue DECIMAL(12, 2) NOT NULL,
        TotalAfterDue DECIMAL(12, 2) NOT NULL,
        Status NVARCHAR(20) NOT NULL CONSTRAINT DF_Bills_Status DEFAULT (N'Unpaid'),
        PaidAmount DECIMAL(12, 2) NULL,
        PaidAt DATE NULL,
        PaidRemarks NVARCHAR(300) NULL,
        CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Bills_CreatedAt DEFAULT (SYSUTCDATETIME()),
        CreatedBy NVARCHAR(150) NULL,
        CONSTRAINT PK_Bills PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT FK_Bills_Residents FOREIGN KEY (ResidentId)
            REFERENCES dbo.Residents (uid),
        CONSTRAINT CK_Bills_Status CHECK (Status IN (N'Unpaid', N'Paid')),
        CONSTRAINT CK_Bills_BillingMonthNumber CHECK (BillingMonthNumber BETWEEN 1 AND 12)
    );

    CREATE UNIQUE NONCLUSTERED INDEX UX_Bills_Resident_Month_BillName
        ON dbo.Bills (ResidentId, BillMonth, BillName);
    CREATE UNIQUE NONCLUSTERED INDEX UX_Bills_ReferenceNo
        ON dbo.Bills (ReferenceNo);
    CREATE NONCLUSTERED INDEX IX_Bills_BillMonth
        ON dbo.Bills (BillMonth, Status);
END
GO

IF COL_LENGTH(N'dbo.Bills', N'ResidentNo') IS NULL
    ALTER TABLE dbo.Bills ADD ResidentNo NVARCHAR(50) NULL;
GO

IF COL_LENGTH(N'dbo.Bills', N'BillingYear') IS NULL
    ALTER TABLE dbo.Bills ADD BillingYear INT NULL;
GO

IF COL_LENGTH(N'dbo.Bills', N'BillingMonthNumber') IS NULL
    ALTER TABLE dbo.Bills ADD BillingMonthNumber INT NULL;
GO

UPDATE b
SET
    BillingYear = YEAR(b.BillMonth),
    BillingMonthNumber = MONTH(b.BillMonth),
    ResidentNo = COALESCE(
        NULLIF(LTRIM(RTRIM(b.ResidentNo)), N''),
        NULLIF(LTRIM(RTRIM(r.ResidentNo)), N''),
        NULLIF(LTRIM(RTRIM(r.CustomerID)), N''))
FROM dbo.Bills b
INNER JOIN dbo.Residents r ON r.uid = b.ResidentId
WHERE b.BillingYear IS NULL
   OR b.BillingMonthNumber IS NULL
   OR b.ResidentNo IS NULL
   OR LTRIM(RTRIM(b.ResidentNo)) = N'';
GO

UPDATE dbo.Bills
SET BillingYear = YEAR(BillMonth)
WHERE BillingYear IS NULL;
GO

UPDATE dbo.Bills
SET BillingMonthNumber = MONTH(BillMonth)
WHERE BillingMonthNumber IS NULL;
GO

IF EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.Bills') AND name = N'BillingYear' AND is_nullable = 1)
BEGIN
    ALTER TABLE dbo.Bills ALTER COLUMN BillingYear INT NOT NULL;
END
GO

IF EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.Bills') AND name = N'BillingMonthNumber' AND is_nullable = 1)
BEGIN
    ALTER TABLE dbo.Bills ALTER COLUMN BillingMonthNumber INT NOT NULL;
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = N'CK_Bills_BillingMonthNumber' AND parent_object_id = OBJECT_ID(N'dbo.Bills'))
BEGIN
    ALTER TABLE dbo.Bills WITH NOCHECK
        ADD CONSTRAINT CK_Bills_BillingMonthNumber CHECK (BillingMonthNumber BETWEEN 1 AND 12);
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Bills_ResidentNo' AND object_id = OBJECT_ID(N'dbo.Bills'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_Bills_ResidentNo ON dbo.Bills (ResidentNo);
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Bills_Year_Month' AND object_id = OBJECT_ID(N'dbo.Bills'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_Bills_Year_Month ON dbo.Bills (BillingYear, BillingMonthNumber, Status);
END
GO

PRINT 'Bills table ready (renamed from MaintenanceBills if needed).';
GO
