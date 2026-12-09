-- Ручная установка в SSMS. Существующие данные не удаляются.
USE master;
GO
IF DB_ID(N'ServiceCenterAppDb') IS NULL CREATE DATABASE ServiceCenterAppDb;
GO
USE ServiceCenterAppDb;
GO
SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF SCHEMA_ID(N'service_center') IS NULL EXEC(N'CREATE SCHEMA service_center');
IF OBJECT_ID(N'service_center.Clients',N'U') IS NULL
CREATE TABLE service_center.Clients(Id int IDENTITY PRIMARY KEY,FullName nvarchar(150) NOT NULL,Phone nvarchar(30) NOT NULL);
IF OBJECT_ID(N'service_center.Users',N'U') IS NULL
CREATE TABLE service_center.Users(
 Id int IDENTITY PRIMARY KEY,Login nvarchar(60) NOT NULL UNIQUE,DisplayName nvarchar(150) NOT NULL,
 PasswordHash varbinary(32) NOT NULL,PasswordSalt varbinary(32) NOT NULL,PasswordIterations int NOT NULL,
 Role nvarchar(20) NOT NULL CHECK(Role IN(N'Administrator',N'Receptionist',N'Master')),
 IsActive bit NOT NULL DEFAULT 1,FailedAttempts int NOT NULL DEFAULT 0,LockedUntilUtc datetime2 NULL,
 SecurityStamp uniqueidentifier NOT NULL DEFAULT NEWID());
IF OBJECT_ID(N'service_center.Devices',N'U') IS NULL
CREATE TABLE service_center.Devices(
 Id int IDENTITY PRIMARY KEY,ClientId int NOT NULL REFERENCES service_center.Clients(Id),
 DeviceType nvarchar(80) NOT NULL,Manufacturer nvarchar(80) NOT NULL,Model nvarchar(150) NOT NULL,
 SerialNumber nvarchar(100) NOT NULL,Appearance nvarchar(1000) NOT NULL,Equipment nvarchar(1000) NOT NULL,Version rowversion NOT NULL);
IF OBJECT_ID(N'service_center.Requests',N'U') IS NULL
CREATE TABLE service_center.Requests(
 Id int IDENTITY PRIMARY KEY,DeviceId int NOT NULL REFERENCES service_center.Devices(Id),
 MasterId int NULL REFERENCES service_center.Users(Id),CreatedById int NOT NULL REFERENCES service_center.Users(Id),
 Status nvarchar(20) NOT NULL CHECK(Status IN(N'New',N'Diagnosis',N'Repair',N'Ready',N'Closed',N'Cancelled')),
 Problem nvarchar(2000) NOT NULL,Diagnosis nvarchar(2000) NOT NULL,WorkDescription nvarchar(2000) NOT NULL,
 EstimatedCost decimal(12,2) NULL CHECK(EstimatedCost>=0),FinalCost decimal(12,2) NULL CHECK(FinalCost>=0),
 CreatedAtUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),ClosedAtUtc datetime2 NULL,Version rowversion NOT NULL);
IF OBJECT_ID(N'service_center.RequestHistory',N'U') IS NULL
CREATE TABLE service_center.RequestHistory(
 Id int IDENTITY PRIMARY KEY,RequestId int NOT NULL REFERENCES service_center.Requests(Id),
 OldStatus nvarchar(20) NULL,NewStatus nvarchar(20) NOT NULL,ChangedById int NOT NULL REFERENCES service_center.Users(Id),
 ChangedAtUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),Comment nvarchar(1000) NOT NULL);
IF OBJECT_ID(N'service_center.SchemaVersions',N'U') IS NULL
CREATE TABLE service_center.SchemaVersions(Version int PRIMARY KEY,AppliedAtUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME());
IF NOT EXISTS(SELECT 1 FROM service_center.SchemaVersions WHERE Version=2)
INSERT service_center.SchemaVersions(Version) VALUES(2);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_ServiceRequests_Master' AND object_id=OBJECT_ID(N'service_center.Requests'))
CREATE INDEX IX_ServiceRequests_Master ON service_center.Requests(MasterId,Status,CreatedAtUtc);
COMMIT;
