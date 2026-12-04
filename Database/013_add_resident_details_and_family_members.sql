-- Add optional resident details and the ResidentFamilyMembers child table.
-- Safe to re-run (idempotent). Apply on the application database BEFORE deploying
-- the matching app change. No USE statement: run against RIS (or ResidentPortal).
--
-- Residents: MoveInDate, OwnerName, OwnerContact, LeaseEndDate (all nullable).
-- Family member count is computed from ResidentFamilyMembers, not stored.
-- If a leftover FamilyMemberCount column exists, it is dropped.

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
-- Optional resident columns
-- ---------------------------------------------------------------------------
IF COL_LENGTH(N'dbo.Residents', N'MoveInDate') IS NULL
    ALTER TABLE dbo.Residents ADD MoveInDate DATE NULL;
GO

IF COL_LENGTH(N'dbo.Residents', N'OwnerName') IS NULL
    ALTER TABLE dbo.Residents ADD OwnerName NVARCHAR(150) NULL;
GO

IF COL_LENGTH(N'dbo.Residents', N'OwnerContact') IS NULL
    ALTER TABLE dbo.Residents ADD OwnerContact NVARCHAR(256) NULL;
GO

IF COL_LENGTH(N'dbo.Residents', N'LeaseEndDate') IS NULL
    ALTER TABLE dbo.Residents ADD LeaseEndDate DATE NULL;
GO

-- Family member count is derived from child rows. Drop a stored column if present.
IF COL_LENGTH(N'dbo.Residents', N'FamilyMemberCount') IS NOT NULL
BEGIN
    DECLARE @df sysname;
    SELECT @df = dc.name
    FROM sys.default_constraints AS dc
    INNER JOIN sys.columns AS c
        ON c.object_id = dc.parent_object_id
       AND c.column_id = dc.parent_column_id
    WHERE dc.parent_object_id = OBJECT_ID(N'dbo.Residents')
      AND c.name = N'FamilyMemberCount';

    IF @df IS NOT NULL
        EXEC(N'ALTER TABLE dbo.Residents DROP CONSTRAINT [' + @df + N']');

    ALTER TABLE dbo.Residents DROP COLUMN FamilyMemberCount;
END
GO

-- ---------------------------------------------------------------------------
-- ResidentFamilyMembers
-- ---------------------------------------------------------------------------
IF OBJECT_ID(N'dbo.ResidentFamilyMembers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ResidentFamilyMembers
    (
        uid INT IDENTITY(1, 1) NOT NULL,
        ResidentId INT NOT NULL,
        FullName NVARCHAR(150) NOT NULL,
        Relationship NVARCHAR(20) NOT NULL,
        Gender NVARCHAR(20) NULL,
        DateOfBirth DATE NULL,
        CNIC NVARCHAR(30) NULL,
        Phone NVARCHAR(30) NULL,
        CardNumber NVARCHAR(50) NULL,
        CardIssuedAt DATE NULL,
        CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_ResidentFamilyMembers_CreatedAt DEFAULT (SYSUTCDATETIME()),
        UpdatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_ResidentFamilyMembers_UpdatedAt DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT PK_ResidentFamilyMembers PRIMARY KEY CLUSTERED (uid),
        CONSTRAINT FK_ResidentFamilyMembers_Residents FOREIGN KEY (ResidentId)
            REFERENCES dbo.Residents (uid) ON DELETE CASCADE,
        CONSTRAINT CK_ResidentFamilyMembers_FullName_NotBlank CHECK (LEN(LTRIM(RTRIM(FullName))) > 0),
        CONSTRAINT CK_ResidentFamilyMembers_Relationship_Valid
            CHECK (Relationship IN (N'Spouse', N'Son', N'Daughter', N'Father', N'Mother', N'Brother', N'Sister', N'Other')),
        CONSTRAINT CK_ResidentFamilyMembers_Gender_Valid
            CHECK (Gender IS NULL OR Gender IN (N'Male', N'Female', N'Other'))
    );

    CREATE INDEX IX_ResidentFamilyMembers_ResidentId
        ON dbo.ResidentFamilyMembers (ResidentId)
        INCLUDE (FullName, Relationship);
END
GO

IF OBJECT_ID(N'dbo.ResidentFamilyMembers', N'U') IS NOT NULL
AND NOT EXISTS (
    SELECT 1
    FROM sys.foreign_keys
    WHERE name = N'FK_ResidentFamilyMembers_Residents'
      AND parent_object_id = OBJECT_ID(N'dbo.ResidentFamilyMembers')
)
    ALTER TABLE dbo.ResidentFamilyMembers
        ADD CONSTRAINT FK_ResidentFamilyMembers_Residents FOREIGN KEY (ResidentId)
            REFERENCES dbo.Residents (uid) ON DELETE CASCADE;
GO

IF OBJECT_ID(N'dbo.ResidentFamilyMembers', N'U') IS NOT NULL
AND NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.ResidentFamilyMembers')
      AND name = N'IX_ResidentFamilyMembers_ResidentId'
)
    CREATE INDEX IX_ResidentFamilyMembers_ResidentId
        ON dbo.ResidentFamilyMembers (ResidentId)
        INCLUDE (FullName, Relationship);
GO

PRINT 'Resident details columns and ResidentFamilyMembers table checked.';
GO
