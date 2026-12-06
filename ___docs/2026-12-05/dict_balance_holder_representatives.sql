USE [GUKV20261002];
GO
IF OBJECT_ID(N'dbo.dict_balance_holder_representatives', N'U') IS NULL
    CREATE TABLE dbo.dict_balance_holder_representatives (name varchar(500) NULL);
GO
