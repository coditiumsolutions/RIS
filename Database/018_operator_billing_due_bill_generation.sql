-- Operator billing profile + multi due-bill generation support on MaintenanceBills.
-- Safe to re-run (idempotent).

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
GO

IF OBJECT_ID(N'dbo.OperatorBillingProfile', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.OperatorBillingProfile
    (
        Id INT NOT NULL CONSTRAINT PK_OperatorBillingProfile PRIMARY KEY,
        BillingMonth DATE NOT NULL,
        IssueDate DATE NOT NULL,
        DueDate DATE NOT NULL,
        LateChargePercent DECIMAL(5, 2) NOT NULL
            CONSTRAINT DF_OperatorBillingProfile_LateChargePercent DEFAULT (10),
        UpdatedAt DATETIME2(0) NOT NULL
            CONSTRAINT DF_OperatorBillingProfile_UpdatedAt DEFAULT (SYSUTCDATETIME()),
        UpdatedBy NVARCHAR(150) NULL,
        CONSTRAINT CK_OperatorBillingProfile_SingleRow CHECK (Id = 1),
        CONSTRAINT CK_OperatorBillingProfile_LateCharge CHECK (LateChargePercent >= 0 AND LateChargePercent <= 100)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.OperatorBillingProfile WHERE Id = 1)
BEGIN
    DECLARE @month DATE = DATEFROMPARTS(YEAR(SYSUTCDATETIME()), MONTH(SYSUTCDATETIME()), 1);
    DECLARE @due DATE = DATEADD(DAY, 9, DATEADD(MONTH, 1, @month)); -- 10th of next month
    INSERT INTO dbo.OperatorBillingProfile (Id, BillingMonth, IssueDate, DueDate, LateChargePercent, UpdatedBy)
    VALUES (1, @month, @month, @due, 10, N'system');
END
GO

IF COL_LENGTH(N'dbo.MaintenanceBills', N'BillName') IS NULL
BEGIN
    ALTER TABLE dbo.MaintenanceBills
        ADD BillName NVARCHAR(50) NULL;
END
GO

UPDATE dbo.MaintenanceBills
SET BillName = N'Maintenance'
WHERE BillName IS NULL OR LTRIM(RTRIM(BillName)) = N'';
GO

IF COL_LENGTH(N'dbo.MaintenanceBills', N'BillName') IS NOT NULL
BEGIN
    ALTER TABLE dbo.MaintenanceBills
        ALTER COLUMN BillName NVARCHAR(50) NOT NULL;
END
GO

IF COL_LENGTH(N'dbo.MaintenanceBills', N'DueBillId') IS NULL
BEGIN
    ALTER TABLE dbo.MaintenanceBills
        ADD DueBillId INT NULL;
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.foreign_keys
    WHERE name = N'FK_MaintenanceBills_ResidentDueBills' AND parent_object_id = OBJECT_ID(N'dbo.MaintenanceBills'))
BEGIN
    ALTER TABLE dbo.MaintenanceBills WITH NOCHECK
        ADD CONSTRAINT FK_MaintenanceBills_ResidentDueBills
        FOREIGN KEY (DueBillId) REFERENCES dbo.ResidentDueBills (uid)
        ON DELETE SET NULL;
END
GO

IF EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_MaintenanceBills_Resident_Month' AND object_id = OBJECT_ID(N'dbo.MaintenanceBills'))
BEGIN
    DROP INDEX UX_MaintenanceBills_Resident_Month ON dbo.MaintenanceBills;
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_MaintenanceBills_Resident_Month_BillName' AND object_id = OBJECT_ID(N'dbo.MaintenanceBills'))
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX UX_MaintenanceBills_Resident_Month_BillName
        ON dbo.MaintenanceBills (ResidentId, BillMonth, BillName);
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_MaintenanceBills_DueBillId' AND object_id = OBJECT_ID(N'dbo.MaintenanceBills'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_MaintenanceBills_DueBillId
        ON dbo.MaintenanceBills (DueBillId)
        WHERE DueBillId IS NOT NULL;
END
GO

PRINT 'OperatorBillingProfile and MaintenanceBills due-bill columns checked.';
GO
