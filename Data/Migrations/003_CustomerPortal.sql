SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF NOT EXISTS(SELECT 1 FROM service_center.SchemaVersions WHERE Version=3)
BEGIN
    ALTER TABLE service_center.Users ADD ClientId int NULL;
    ALTER TABLE service_center.Users ADD CONSTRAINT FK_ServiceUser_Client FOREIGN KEY(ClientId) REFERENCES service_center.Clients(Id);
    EXEC(N'CREATE UNIQUE INDEX UX_ServiceUser_Client ON service_center.Users(ClientId) WHERE ClientId IS NOT NULL');
    -- Старые CHECK имели автоматически присвоенные имена: ищем по столбцу, не по имени.
    DECLARE @sql nvarchar(max)=N'';
    SELECT @sql=@sql+N'ALTER TABLE service_center.Users DROP CONSTRAINT '+QUOTENAME(name)+N';'
    FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'service_center.Users') AND definition LIKE N'%Role%';
    EXEC sp_executesql @sql;
    ALTER TABLE service_center.Users ADD CONSTRAINT CK_ServiceUser_Role CHECK(Role IN(N'Administrator',N'Receptionist',N'Master',N'Customer'));
    EXEC(N'ALTER TABLE service_center.Users ADD CONSTRAINT CK_ServiceUser_Client CHECK((Role=N''Customer'' AND ClientId IS NOT NULL) OR (Role<>N''Customer'' AND ClientId IS NULL))');
    SET @sql=N'';
    SELECT @sql=@sql+N'ALTER TABLE service_center.Requests DROP CONSTRAINT '+QUOTENAME(name)+N';'
    FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'service_center.Requests') AND definition LIKE N'%Status%';
    EXEC sp_executesql @sql;
    ALTER TABLE service_center.Requests ADD CONSTRAINT CK_ServiceRequest_Status CHECK(Status IN(N'Submitted',N'New',N'Diagnosis',N'Repair',N'Ready',N'Closed',N'Cancelled'));
    INSERT service_center.SchemaVersions(Version) VALUES(3);
END;
COMMIT;
