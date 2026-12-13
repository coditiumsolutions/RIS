-- Assign proper ResidentNo values: RES + 4 digits (e.g. RES0001).
-- Updates NULL/blank and non-standard values (e.g. CustomerID copies like SEED-qa.resident).
-- Safe to re-run (idempotent for already-standard RES#### values).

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

DECLARE @maxSeq INT =
(
    SELECT ISNULL(MAX(TRY_CAST(SUBSTRING(ResidentNo, 4, 4) AS INT)), 0)
    FROM dbo.Residents
    WHERE ResidentNo LIKE N'RES[0-9][0-9][0-9][0-9]'
      AND LEN(LTRIM(RTRIM(ResidentNo))) = 7
);

;WITH NeedNo AS
(
    SELECT
        uid,
        ROW_NUMBER() OVER (ORDER BY uid) AS rn
    FROM dbo.Residents
    WHERE ResidentNo IS NULL
       OR LTRIM(RTRIM(ResidentNo)) = N''
       OR ResidentNo NOT LIKE N'RES[0-9][0-9][0-9][0-9]'
       OR LEN(LTRIM(RTRIM(ResidentNo))) <> 7
)
UPDATE r
SET ResidentNo = N'RES' + RIGHT(N'0000' + CAST(@maxSeq + n.rn AS NVARCHAR(10)), 4)
FROM dbo.Residents AS r
INNER JOIN NeedNo AS n ON n.uid = r.uid;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_Residents_ResidentNo' AND object_id = OBJECT_ID(N'dbo.Residents'))
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX IX_Residents_ResidentNo
        ON dbo.Residents (ResidentNo)
        WHERE ResidentNo IS NOT NULL;
END
GO

PRINT 'ResidentNo standardized to RES####.';
GO
