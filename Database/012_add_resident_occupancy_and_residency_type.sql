-- Add Residents.Occupancy (Residing/Vacant) and Residents.ResidencyType (Owner/Tenant).
-- Safe to re-run (idempotent). Apply on the application database BEFORE deploying the
-- matching app change. On the current production server the database name is RIS;
-- older environments may still use ResidentPortal. This script has no USE so it
-- can be run against either name (sqlcmd -d RIS -i ...).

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

-- ---------------------------------------------------------------------------
-- Occupancy
-- ---------------------------------------------------------------------------
IF COL_LENGTH(N'dbo.Residents', N'Occupancy') IS NULL
BEGIN
    ALTER TABLE dbo.Residents ADD Occupancy NVARCHAR(20) NOT NULL
        CONSTRAINT DF_Residents_Occupancy DEFAULT (N'Residing');
END
GO

IF EXISTS (
    SELECT 1
    FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.Residents')
      AND name = N'Occupancy'
      AND is_nullable = 1
)
BEGIN
    UPDATE dbo.Residents
    SET Occupancy = N'Residing'
    WHERE Occupancy IS NULL
       OR LTRIM(RTRIM(Occupancy)) = N'';

    ALTER TABLE dbo.Residents ALTER COLUMN Occupancy NVARCHAR(20) NOT NULL;
END
GO

IF COL_LENGTH(N'dbo.Residents', N'Occupancy') IS NOT NULL
BEGIN
    UPDATE dbo.Residents
    SET Occupancy = N'Residing'
    WHERE Occupancy IS NULL
       OR Occupancy NOT IN (N'Residing', N'Vacant');
END
GO

IF COL_LENGTH(N'dbo.Residents', N'Occupancy') IS NOT NULL
AND NOT EXISTS (
    SELECT 1
    FROM sys.default_constraints
    WHERE parent_object_id = OBJECT_ID(N'dbo.Residents')
      AND name = N'DF_Residents_Occupancy'
)
BEGIN
    ALTER TABLE dbo.Residents
        ADD CONSTRAINT DF_Residents_Occupancy DEFAULT (N'Residing') FOR Occupancy;
END
GO

IF COL_LENGTH(N'dbo.Residents', N'Occupancy') IS NOT NULL
AND NOT EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE parent_object_id = OBJECT_ID(N'dbo.Residents')
      AND name = N'CK_Residents_Occupancy_Valid'
)
BEGIN
    ALTER TABLE dbo.Residents
        ADD CONSTRAINT CK_Residents_Occupancy_Valid
        CHECK (Occupancy IN (N'Residing', N'Vacant'));
END
GO

-- ---------------------------------------------------------------------------
-- ResidencyType
-- ---------------------------------------------------------------------------
IF COL_LENGTH(N'dbo.Residents', N'ResidencyType') IS NULL
BEGIN
    ALTER TABLE dbo.Residents ADD ResidencyType NVARCHAR(20) NOT NULL
        CONSTRAINT DF_Residents_ResidencyType DEFAULT (N'Owner');
END
GO

IF EXISTS (
    SELECT 1
    FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.Residents')
      AND name = N'ResidencyType'
      AND is_nullable = 1
)
BEGIN
    UPDATE dbo.Residents
    SET ResidencyType = N'Owner'
    WHERE ResidencyType IS NULL
       OR LTRIM(RTRIM(ResidencyType)) = N'';

    ALTER TABLE dbo.Residents ALTER COLUMN ResidencyType NVARCHAR(20) NOT NULL;
END
GO

IF COL_LENGTH(N'dbo.Residents', N'ResidencyType') IS NOT NULL
BEGIN
    UPDATE dbo.Residents
    SET ResidencyType = N'Owner'
    WHERE ResidencyType IS NULL
       OR ResidencyType NOT IN (N'Owner', N'Tenant');
END
GO

IF COL_LENGTH(N'dbo.Residents', N'ResidencyType') IS NOT NULL
AND NOT EXISTS (
    SELECT 1
    FROM sys.default_constraints
    WHERE parent_object_id = OBJECT_ID(N'dbo.Residents')
      AND name = N'DF_Residents_ResidencyType'
)
BEGIN
    ALTER TABLE dbo.Residents
        ADD CONSTRAINT DF_Residents_ResidencyType DEFAULT (N'Owner') FOR ResidencyType;
END
GO

IF COL_LENGTH(N'dbo.Residents', N'ResidencyType') IS NOT NULL
AND NOT EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE parent_object_id = OBJECT_ID(N'dbo.Residents')
      AND name = N'CK_Residents_ResidencyType_Valid'
)
BEGIN
    ALTER TABLE dbo.Residents
        ADD CONSTRAINT CK_Residents_ResidencyType_Valid
        CHECK (ResidencyType IN (N'Owner', N'Tenant'));
END
GO

PRINT 'Residents.Occupancy and Residents.ResidencyType columns/constraints checked.';
GO
