-- Per-resident fixed billing amount and billing status.
-- Safe to re-run (idempotent).

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
GO

IF COL_LENGTH(N'dbo.Residents', N'FixedBillingAmount') IS NULL
BEGIN
    ALTER TABLE dbo.Residents
        ADD FixedBillingAmount DECIMAL(12, 2) NULL;
END
GO

IF COL_LENGTH(N'dbo.Residents', N'BillingStatus') IS NULL
BEGIN
    ALTER TABLE dbo.Residents
        ADD BillingStatus NVARCHAR(20) NOT NULL
            CONSTRAINT DF_Residents_BillingStatus DEFAULT (N'Active');
END
GO

IF OBJECT_ID(N'dbo.CK_Residents_BillingStatus', N'C') IS NULL
BEGIN
    ALTER TABLE dbo.Residents
        ADD CONSTRAINT CK_Residents_BillingStatus
            CHECK (BillingStatus IN (N'Active', N'Suspended', N'Exempt'));
END
GO

PRINT 'Resident billing fields checked.';
GO
