-- Optional complaint service charges billed as a separate dbo.Bills row ("Service Charges").
-- Safe to re-run (idempotent column / index / FK checks).

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
GO

IF COL_LENGTH(N'dbo.Complaints', N'ChargeAmount') IS NULL
BEGIN
    ALTER TABLE dbo.Complaints ADD ChargeAmount DECIMAL(12, 2) NULL;
END
GO

IF COL_LENGTH(N'dbo.Complaints', N'ChargeBillingYear') IS NULL
BEGIN
    ALTER TABLE dbo.Complaints ADD ChargeBillingYear INT NULL;
END
GO

IF COL_LENGTH(N'dbo.Complaints', N'ChargeBillingMonth') IS NULL
BEGIN
    ALTER TABLE dbo.Complaints ADD ChargeBillingMonth INT NULL;
END
GO

IF COL_LENGTH(N'dbo.Complaints', N'ServiceChargesBillId') IS NULL
BEGIN
    ALTER TABLE dbo.Complaints ADD ServiceChargesBillId INT NULL;
END
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = N'CK_Complaints_ChargeBillingMonth'
      AND parent_object_id = OBJECT_ID(N'dbo.Complaints'))
BEGIN
    ALTER TABLE dbo.Complaints WITH CHECK
    ADD CONSTRAINT CK_Complaints_ChargeBillingMonth
        CHECK (ChargeBillingMonth IS NULL OR (ChargeBillingMonth BETWEEN 1 AND 12));
END
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = N'CK_Complaints_ChargeAmount_NonNegative'
      AND parent_object_id = OBJECT_ID(N'dbo.Complaints'))
BEGIN
    ALTER TABLE dbo.Complaints WITH CHECK
    ADD CONSTRAINT CK_Complaints_ChargeAmount_NonNegative
        CHECK (ChargeAmount IS NULL OR ChargeAmount >= 0);
END
GO

IF OBJECT_ID(N'dbo.Bills', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.Complaints', N'ServiceChargesBillId') IS NOT NULL
   AND NOT EXISTS (
        SELECT 1
        FROM sys.foreign_keys
        WHERE name = N'FK_Complaints_ServiceChargesBill'
          AND parent_object_id = OBJECT_ID(N'dbo.Complaints'))
BEGIN
    ALTER TABLE dbo.Complaints WITH CHECK
    ADD CONSTRAINT FK_Complaints_ServiceChargesBill
        FOREIGN KEY (ServiceChargesBillId) REFERENCES dbo.Bills (Id);
END
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_Complaints_ServiceChargesPending'
      AND object_id = OBJECT_ID(N'dbo.Complaints'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_Complaints_ServiceChargesPending
        ON dbo.Complaints (ResidentId, ChargeBillingYear, ChargeBillingMonth)
        INCLUDE (ChargeAmount, ServiceChargesBillId)
        WHERE ChargeAmount IS NOT NULL
          AND ChargeAmount > 0
          AND ServiceChargesBillId IS NULL;
END
GO
