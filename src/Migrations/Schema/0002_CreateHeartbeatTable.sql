-- One row per run of the heartbeat function (src/Functions/Heartbeat). Unlike dbo.Task, the database sets both columns: the
-- function inserts with plain SQL (DEFAULT VALUES), without the API's SqlServerGuid.
CREATE TABLE dbo.Heartbeat
(
    Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_Heartbeat_Id DEFAULT NEWSEQUENTIALID()
                                          CONSTRAINT PK_Heartbeat PRIMARY KEY CLUSTERED,
    CreatedDate DATETIMEOFFSET   NOT NULL CONSTRAINT DF_Heartbeat_CreatedDate DEFAULT SYSDATETIMEOFFSET()
);
