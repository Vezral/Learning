-- Id has no default: the app generates it in SQL Server's UNIQUEIDENTIFIER sort order (Api/Common/SqlServerGuid.cs),
-- so new rows append to the clustered index instead of fragmenting it. The app sets both dates on insert and
-- UpdatedDate again on every update.
CREATE TABLE dbo.Task
(
    Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_Task PRIMARY KEY CLUSTERED,
    Title       NVARCHAR(100)    NOT NULL,
    Description NVARCHAR(MAX)    NULL,
    CreatedDate DATETIMEOFFSET   NOT NULL,
    UpdatedDate DATETIMEOFFSET   NOT NULL
);
