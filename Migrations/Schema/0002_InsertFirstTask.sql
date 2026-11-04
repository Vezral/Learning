-- Fixed Id in the app's format (Api/Common/SqlServerGuid.cs): the last group is the Unix time in milliseconds
-- (2026-11-04T00:00:00Z), the third starts with the version (7).
DECLARE @now DATETIMEOFFSET = TODATETIMEOFFSET(SYSUTCDATETIME(), 0);

INSERT INTO dbo.Task (Id, Title, Description, CreatedDate, UpdatedDate)
VALUES ('3f2b8c1e-7d4a-7e5f-9a6b-01a1a3dafc00', N'Try the Task API', N'List, create, update and delete tasks at /tasks.',
        @now, @now);
