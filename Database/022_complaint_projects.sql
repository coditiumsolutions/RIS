-- Complaints.Projects: comma-separated selected project names.
-- Options come from AppSettings SettingKey = 'Projects' (comma/newline separated).

IF COL_LENGTH('dbo.Complaints', 'Projects') IS NULL
BEGIN
    ALTER TABLE dbo.Complaints ADD Projects nvarchar(1000) NULL;
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.AppSettings WHERE SettingKey = N'Projects')
BEGIN
    INSERT INTO dbo.AppSettings (SettingKey, SettingValue, Description, UpdatedAt)
    VALUES (
        N'Projects',
        N'Residential, Sports City, Paradise, Misc, Ali Block, Quaid Block, Iqbal Villas, Mid Way Commercial',
        N'Comma-separated project options for complaint Project multi-select',
        SYSUTCDATETIME()
    );
END
GO
