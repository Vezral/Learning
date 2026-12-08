-- The heartbeat function's managed identity as a database user that can only add and read heartbeats (SELECT, so an
-- INSERT can return the new row with OUTPUT). Same pattern as 0001_AppUser.sql; runs on every deployment, so it must
-- stay idempotent.
DECLARE @sid VARBINARY(16) = CONVERT(VARBINARY(16), CONVERT(UNIQUEIDENTIFIER, N'$IdentityClientId$'));

-- A recreated identity keeps its name but gets a new client ID: replace the stale user.
IF EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'$IdentityName$' AND sid <> @sid)
    DROP USER [$IdentityName$];

IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'$IdentityName$')
BEGIN
    DECLARE @sql NVARCHAR(MAX) =
        N'CREATE USER [$IdentityName$] WITH SID = ' + CONVERT(NVARCHAR(MAX), @sid, 1) + N', TYPE = E;';
    EXEC sys.sp_executesql @sql;
END;

GRANT INSERT, SELECT ON dbo.Heartbeat TO [$IdentityName$];
