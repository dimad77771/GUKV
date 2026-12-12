SET XACT_ABORT ON;
BEGIN TRANSACTION;

DECLARE @period_id int;
SELECT @period_id = MIN(id)
FROM dbo.dict_rent_period WITH (HOLDLOCK)
WHERE is_active = 1
HAVING COUNT(*) = 1;

IF @period_id IS NULL
    THROW 50001, 'Expected exactly one active rent period.', 1;

IF COL_LENGTH('dbo.reports1nf_arenda_inspections', 'rent_period_id') IS NULL
    ALTER TABLE dbo.reports1nf_arenda_inspections ADD rent_period_id int NULL;

-- Compile after ADD and preserve assigned periods on subsequent deployments.
IF COLUMNPROPERTY(OBJECT_ID('dbo.reports1nf_arenda_inspections'), 'rent_period_id', 'AllowsNull') = 1
BEGIN
    EXEC sys.sp_executesql N'
        UPDATE dbo.reports1nf_arenda_inspections
        SET rent_period_id = @period_id
        WHERE rent_period_id IS NULL;

        ALTER TABLE dbo.reports1nf_arenda_inspections ALTER COLUMN rent_period_id int NOT NULL;',
        N'@period_id int', @period_id;
END;

IF OBJECT_ID('dbo.FK_arenda_inspections_rent_period', 'F') IS NULL
    ALTER TABLE dbo.reports1nf_arenda_inspections WITH CHECK
        ADD CONSTRAINT FK_arenda_inspections_rent_period
        FOREIGN KEY (rent_period_id) REFERENCES dbo.dict_rent_period (id);

COMMIT TRANSACTION;
