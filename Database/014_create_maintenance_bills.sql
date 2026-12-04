-- Create the MaintenanceBills table (monthly maintenance billing).
-- Safe to re-run (idempotent). Apply on the application database BEFORE deploying
-- the matching app change. No USE statement: run against RIS (or ResidentPortal).
--
-- One row per resident per bill month (BillMonth is always the first day of the month).
-- Arrears = principal (Amount) of the resident's earlier unpaid bills, captured at generation time.
-- TotalWithinDue = Amount + Arrears. TotalAfterDue = TotalWithinDue + LateCharge.

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
GO

IF OBJECT_ID(N'dbo.Residents', N'U') IS NULL
BEGIN
    RAISERROR('dbo.Residents does not exist.', 16, 1);
    RETURN;
END
GO

IF OBJECT_ID(N'dbo.MaintenanceBills', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MaintenanceBills
    (
        Id INT IDENTITY(1, 1) NOT NULL,
        ResidentId INT NOT NULL,
        BillMonth DATE NOT NULL,
        ReferenceNo NVARCHAR(80) NOT NULL,
        IssueDate DATE NOT NULL,
        DueDate DATE NOT NULL,
        Amount DECIMAL(12, 2) NOT NULL,
        Arrears DECIMAL(12, 2) NOT NULL CONSTRAINT DF_MaintenanceBills_Arrears DEFAULT (0),
        LateCharge DECIMAL(12, 2) NOT NULL CONSTRAINT DF_MaintenanceBills_LateCharge DEFAULT (0),
        TotalWithinDue DECIMAL(12, 2) NOT NULL,
        TotalAfterDue DECIMAL(12, 2) NOT NULL,
        Status NVARCHAR(20) NOT NULL CONSTRAINT DF_MaintenanceBills_Status DEFAULT (N'Unpaid'),
        PaidAmount DECIMAL(12, 2) NULL,
        PaidAt DATE NULL,
        PaidRemarks NVARCHAR(300) NULL,
        CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_MaintenanceBills_CreatedAt DEFAULT (SYSUTCDATETIME()),
        CreatedBy NVARCHAR(150) NULL,
        CONSTRAINT PK_MaintenanceBills PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT FK_MaintenanceBills_Residents FOREIGN KEY (ResidentId)
            REFERENCES dbo.Residents (uid),
        CONSTRAINT CK_MaintenanceBills_Status CHECK (Status IN (N'Unpaid', N'Paid'))
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_MaintenanceBills_Resident_Month' AND object_id = OBJECT_ID(N'dbo.MaintenanceBills'))
    CREATE UNIQUE NONCLUSTERED INDEX UX_MaintenanceBills_Resident_Month
        ON dbo.MaintenanceBills (ResidentId, BillMonth);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_MaintenanceBills_ReferenceNo' AND object_id = OBJECT_ID(N'dbo.MaintenanceBills'))
    CREATE UNIQUE NONCLUSTERED INDEX UX_MaintenanceBills_ReferenceNo
        ON dbo.MaintenanceBills (ReferenceNo);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_MaintenanceBills_BillMonth' AND object_id = OBJECT_ID(N'dbo.MaintenanceBills'))
    CREATE NONCLUSTERED INDEX IX_MaintenanceBills_BillMonth
        ON dbo.MaintenanceBills (BillMonth, Status);
GO
