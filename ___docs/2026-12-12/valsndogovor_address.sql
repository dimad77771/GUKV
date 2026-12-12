SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF COL_LENGTH('dbo.valsndogovor', 'street') IS NULL
    ALTER TABLE dbo.valsndogovor ADD street varchar(4000) NULL;

IF COL_LENGTH('dbo.valsndogovor', 'house_number') IS NULL
    ALTER TABLE dbo.valsndogovor ADD house_number varchar(4000) NULL;

-- Compile after ALTER TABLE. Only backfill an uninitialized pair of columns
-- so a later run cannot restore addresses cleared by a user.
EXEC sys.sp_executesql N'
IF NOT EXISTS (SELECT 1 FROM dbo.valsndogovor WHERE street IS NOT NULL OR house_number IS NOT NULL)
BEGIN
    DECLARE @marker nchar(1) = NCHAR(8470); -- numero sign
    UPDATE v
    SET street = CASE
            WHEN split_at IS NULL THEN v.address
            WHEN RIGHT(prefix, 1) = '','' THEN RTRIM(LEFT(prefix, LEN(prefix) - 1))
            ELSE prefix END,
        house_number = LTRIM(RTRIM(SUBSTRING(v.address, split_at + 1, 4000)))
    FROM dbo.valsndogovor AS v
    CROSS APPLY (SELECT CHARINDEX(@marker, v.address) AS pos) AS first_marker
    CROSS APPLY (SELECT CASE WHEN pos > 0 AND CHARINDEX(@marker, v.address, pos + 1) = 0
                             THEN pos END AS split_at) AS single_marker
    CROSS APPLY (SELECT LTRIM(RTRIM(LEFT(v.address, split_at - 1))) AS prefix) AS street_part
    WHERE v.address IS NOT NULL;
END';

COMMIT TRANSACTION;
