-- Add PaymentMethod on dbo.Bills for staff Pay Bills collection.
-- Safe to re-run (idempotent).

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
GO

IF COL_LENGTH(N'dbo.Bills', N'PaymentMethod') IS NULL
BEGIN
    ALTER TABLE dbo.Bills ADD PaymentMethod NVARCHAR(40) NULL;
END
GO

PRINT 'Bills.PaymentMethod ready.';
GO
