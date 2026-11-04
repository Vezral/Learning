-- The app's managed identity as a database user that can read and write data, but not change the schema.
-- WITH SID (the identity's client ID) and TYPE = E create the Entra user without a directory lookup, so the server
-- needs no Microsoft Graph permissions. Runs on every deployment, so it must stay idempotent.
DECLARE @sid VARBINARY(16) = CONVERT(VARBINARY(16), CONVERT(UNIQUEIDENTIFIER, N'$AppIdentityClientId$'));

-- A recreated identity keeps its name but gets a new client ID: replace the stale user.
IF EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'$AppIdentityName$' AND sid <> @sid)
    DROP USER [$AppIdentityName$];

IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'$AppIdentityName$')
BEGIN
    DECLARE @sql NVARCHAR(MAX) =
        N'CREATE USER [$AppIdentityName$] WITH SID = ' + CONVERT(NVARCHAR(MAX), @sid, 1) + N', TYPE = E;';
    EXEC sys.sp_executesql @sql;
END;

ALTER ROLE db_datareader ADD MEMBER [$AppIdentityName$];
ALTER ROLE db_datawriter ADD MEMBER [$AppIdentityName$];
