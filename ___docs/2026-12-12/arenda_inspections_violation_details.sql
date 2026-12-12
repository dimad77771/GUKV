SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF COL_LENGTH('dbo.reports1nf_arenda_inspections', 'violation_description') IS NULL
    ALTER TABLE dbo.reports1nf_arenda_inspections ADD violation_description nvarchar(max) NULL;

IF COL_LENGTH('dbo.reports1nf_arenda_inspections', 'measures_taken') IS NULL
    ALTER TABLE dbo.reports1nf_arenda_inspections ADD measures_taken nvarchar(max) NULL;

IF COL_LENGTH('dbo.reports1nf_arenda_inspections', 'violation_resolution') IS NULL
    ALTER TABLE dbo.reports1nf_arenda_inspections ADD violation_resolution nvarchar(max) NULL;

COMMIT TRANSACTION;
