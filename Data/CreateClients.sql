-- Запускать в SSMS на сервере из Server.txt.
-- Базы и таблицы других заданий не затрагиваются.
USE master;
GO
IF DB_ID(N'ServiceCenterAppDb') IS NULL
    CREATE DATABASE ServiceCenterAppDb;
GO
USE ServiceCenterAppDb;
GO
IF SCHEMA_ID(N'service_center') IS NULL
    EXEC(N'CREATE SCHEMA service_center');
GO
IF OBJECT_ID(N'service_center.Clients', N'U') IS NULL
BEGIN
    CREATE TABLE service_center.Clients
    (
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_ServiceCenterClients PRIMARY KEY,
        FullName nvarchar(150) NOT NULL,
        Phone nvarchar(30) NOT NULL
    );
END;
GO
