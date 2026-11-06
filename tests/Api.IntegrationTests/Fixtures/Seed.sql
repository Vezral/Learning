-- Fixed rows for the GET endpoint snapshots (GetEndpointsTests): fixed Ids and dates, so the responses never change.
-- Runs on an empty database (SeededApiFactory resets it first). Ids are in SqlServerGuid format; the last group orders
-- them.
INSERT INTO dbo.Task (Id, Title, Description, CreatedDate, UpdatedDate)
VALUES ('5f1c2d3e-4b5a-7c6d-8e9f-019b7cc71000', N'Seeded task', N'With a description',
        '2026-01-01T00:00:00+00:00', '2026-01-01T00:00:00+00:00'),
       ('6a2b3c4d-5e6f-7a8b-9c0d-019b821b6c00', N'Updated task', NULL,
        '2026-01-02T00:00:00+00:00', '2026-01-03T12:30:00+00:00');
