SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF NOT EXISTS(SELECT 1 FROM service_center.SchemaVersions WHERE Version=4)
BEGIN
    ALTER TABLE service_center.Requests ADD ReceivedAtUtc datetime2 NULL;
    -- У старых ремонтов дата приёма совпадала с датой создания.
    EXEC(N'UPDATE service_center.Requests SET ReceivedAtUtc=CreatedAtUtc WHERE Status NOT IN(N''Submitted'',N''Cancelled'')');
    INSERT service_center.SchemaVersions(Version) VALUES(4);
END;
COMMIT;
