-- Residents.PropertyZone + AppSettings Zone options for Property Zone dropdown.
-- Safe to re-run (idempotent).

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
GO

IF COL_LENGTH(N'dbo.Residents', N'PropertyZone') IS NULL
BEGIN
    ALTER TABLE dbo.Residents ADD PropertyZone NVARCHAR(50) NULL;
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.AppSettings WHERE SettingKey = N'Zone')
BEGIN
    INSERT INTO dbo.AppSettings (SettingKey, SettingValue, Description, UpdatedAt)
    VALUES (
        N'Zone',
        N'Plaza-1, Plaza-2, Plaza-Blue, Plaza-Green',
        N'Comma-separated Property Zone options for resident create/edit',
        SYSUTCDATETIME()
    );
END
ELSE
BEGIN
    UPDATE dbo.AppSettings
    SET SettingValue = N'Plaza-1, Plaza-2, Plaza-Blue, Plaza-Green',
        Description = COALESCE(NULLIF(LTRIM(RTRIM(Description)), N''), N'Comma-separated Property Zone options for resident create/edit'),
        UpdatedAt = SYSUTCDATETIME()
    WHERE SettingKey = N'Zone'
      AND (
          SettingValue IS NULL
          OR LTRIM(RTRIM(SettingValue)) = N''
      );
END
GO

PRINT 'Residents.PropertyZone and AppSettings Zone ready.';
GO
