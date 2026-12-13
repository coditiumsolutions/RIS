-- Add ResidentNo on Residents and create monthly due-bill templates.
-- Safe to re-run (idempotent).

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
GO

IF COL_LENGTH(N'dbo.Residents', N'ResidentNo') IS NULL
BEGIN
    ALTER TABLE dbo.Residents
        ADD ResidentNo NVARCHAR(50) NULL;
END
GO

-- Backfill from CustomerID where blank.
UPDATE dbo.Residents
SET ResidentNo = CustomerID
WHERE ResidentNo IS NULL OR LTRIM(RTRIM(ResidentNo)) = N'';
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Residents_ResidentNo' AND object_id = OBJECT_ID(N'dbo.Residents'))
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX IX_Residents_ResidentNo
        ON dbo.Residents (ResidentNo)
        WHERE ResidentNo IS NOT NULL;
END
GO

IF OBJECT_ID(N'dbo.ResidentDueBills', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ResidentDueBills
    (
        uid INT IDENTITY(1, 1) NOT NULL,
        ResidentId INT NOT NULL,
        BillName NVARCHAR(50) NOT NULL,
        BillAmount DECIMAL(12, 2) NOT NULL,
        BillDiscount DECIMAL(12, 2) NOT NULL CONSTRAINT DF_ResidentDueBills_BillDiscount DEFAULT (0),
        BillTotal DECIMAL(12, 2) NOT NULL,
        Status NVARCHAR(20) NOT NULL CONSTRAINT DF_ResidentDueBills_Status DEFAULT (N'Active'),
        CreatedOn DATETIME2(0) NOT NULL CONSTRAINT DF_ResidentDueBills_CreatedOn DEFAULT (SYSUTCDATETIME()),
        CreatedBy NVARCHAR(150) NULL,
        UpdatedOn DATETIME2(0) NULL,
        UpdatedBy NVARCHAR(150) NULL,
        CONSTRAINT PK_ResidentDueBills PRIMARY KEY CLUSTERED (uid),
        CONSTRAINT FK_ResidentDueBills_Residents FOREIGN KEY (ResidentId)
            REFERENCES dbo.Residents (uid) ON DELETE CASCADE,
        CONSTRAINT CK_ResidentDueBills_BillAmount CHECK (BillAmount >= 0),
        CONSTRAINT CK_ResidentDueBills_BillDiscount CHECK (BillDiscount >= 0),
        CONSTRAINT CK_ResidentDueBills_BillTotal CHECK (BillTotal >= 0),
        CONSTRAINT CK_ResidentDueBills_Status CHECK (Status IN (N'Active', N'Inactive')),
        CONSTRAINT CK_ResidentDueBills_BillName_NotBlank CHECK (LEN(LTRIM(RTRIM(BillName))) > 0)
    );
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_ResidentDueBills_Resident_BillName' AND object_id = OBJECT_ID(N'dbo.ResidentDueBills'))
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX UX_ResidentDueBills_Resident_BillName
        ON dbo.ResidentDueBills (ResidentId, BillName);
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_ResidentDueBills_ResidentId' AND object_id = OBJECT_ID(N'dbo.ResidentDueBills'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_ResidentDueBills_ResidentId
        ON dbo.ResidentDueBills (ResidentId, Status);
END
GO

PRINT 'ResidentNo and ResidentDueBills checked.';
GO
