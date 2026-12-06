USE [GUKV20261002];
GO

IF OBJECT_ID(N'dbo.reports1nf_arenda_inspection_attachfiles', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.reports1nf_arenda_inspection_attachfiles (
        id int IDENTITY(1, 1) NOT NULL,
        inspection_id int NOT NULL,
        file_name varchar(255) NOT NULL,
        file_ext varchar(255) NOT NULL,
        modify_date datetime NOT NULL,
        modified_by varchar(128) NOT NULL,
        CONSTRAINT PK_reports1nf_arenda_inspection_attachfiles PRIMARY KEY CLUSTERED (id),
        CONSTRAINT FK_reports1nf_arenda_inspection_attachfiles_inspection
            FOREIGN KEY (inspection_id) REFERENCES dbo.reports1nf_arenda_inspections (id)
            ON DELETE CASCADE,
        CONSTRAINT UQ_reports1nf_arenda_inspection_attachfiles_name
            UNIQUE (inspection_id, file_name, file_ext)
    );
END;
GO
