# 009: Dev data, exported from a local database, also the GET snapshots' data

- **Started:** 2026-11-07
- **Status:** done (2026-11-07)

## Goal

A new local database starts with realistic data, kept up to date by the developer who changes the schema, and never
reaching production. The same data replaces the hand-written `Seed.sql` behind the GET endpoint snapshots.

## Decisions

- **Exported, not hand-written or generated**: at the start of a task the developer resets to main's data, adds the
  migrations, creates data through the API, then `just db-export-dev-data` rewrites `src/Migrations/DevData`. The data
  passes the app's validation and has real server-set values (`Id`, dates).
- **Export format for small diffs and easy merges**: one file per table, one `INSERT` per line, rows in primary key
  order, values formatted the same every time. Two branches adding rows conflict only as "keep both".
- **Loaded only into a new database, and only with `LoadDevData`** (set in `compose.yaml`): "new" is no schema
  script journaled before this run (`SchemaMigrator.IsNew`, checked before the upgrade). An existing database is never
  touched, so plain `INSERT`s are enough; `just docker-reset-db` gets the latest. The setting keeps it out of a new
  Azure database. Loaded parents first, in one transaction.
- **The Migrations app owns it** (load and export): it has the connection settings and runs at the right moment.
  `DatabaseSchema` moved there from the tests, now with primary key columns; the tests' seed generator uses it.
- **The GET snapshots (`GetEndpointsTests`) run on the dev data** (`SeededApiFactory` calls `DevData.LoadAsync`):
  any dev-data change is reviewed as a snapshot diff, and the export → load → API → JSON round trip is tested (value
  formatting, precision, culture). Every other test inserts its own minimal rows, so its assertions never depend on
  the dev data.
- **Tried first and dropped: test seeds generated from the schema.** A generator (an explicit xUnit test,
  `just db-generate-seed-data`) wrote two fixed rows per table from `sys` catalog views: foreign key order,
  `SqlServerGuid`-format Ids, identity inserts, computed and rowversion columns skipped. It worked (a throwaway test
  with foreign keys, a self-reference and short unique columns found and fixed a truncation bug), but meant a second
  data set to maintain, with meaningless values ("Title 1"). The schema reader survived as `DatabaseSchema`.
- **`0002_InsertFirstTask` removed** (its content is now a DevData row): DbUp ignores journal entries without a
  script, so existing databases are unaffected; production keeps the row it already has.
- **Guard: `Migrations.IntegrationTests`** (own project, by the one-project-per-kind rule; its own small
  `SqlServerFixture`): loading `DevData` into the current schema and exporting again must give the committed files.
  Catches a script that no longer runs, a schema change nobody exported, and hand edits.
- **The export's connection string is a recipe parameter exported as `ConnectionStrings__Database`** (`just` loads
  `.env`), so the password is never echoed; `just` 1.46 has no per-recipe environment attribute, and a global
  `export` would reach the integration tests too.

## Steps

- [x] `DatabaseSchema` (moved, primary keys), `DevData` (load, export), `SchemaMigrator.IsNew`, `Program.cs`
  (`LoadDevData`, `ExportDevData`), `DevData\*.sql` embedded; `compose.yaml` sets `LoadDevData`.
- [x] `0002_InsertFirstTask.sql` removed.
- [x] `just db-export-dev-data`.
- [x] `tests/Migrations.IntegrationTests` (`DevDataTests`, `SchemaMigratorTests`).
- [x] `SeededApiFactory` loads the dev data; `Seed.sql` removed; `GetEndpointsTests` snapshots re-approved.
- [x] First `DevData/dbo.Task.sql`: four tasks created through the API (one without a description, one updated).
- [x] `migrations.md`, `tests.md`, `justfile.md` (new), `README.md` (*Dev data*), `CLAUDE.md`, backlog.

## Verification

- First data created in a temporary database (`Learning_DevDataInit`) on the local SQL Server, through the API, and
  exported with `just db-export-dev-data "<connection string>"`; the local `Learning` database was not touched.
- A new database with `LoadDevData`: "Loaded dev data into dbo.Task", 4 rows; run again: "Not a new database:
  skipping dev data"; a new database without the setting: 0 rows. The temporary databases were dropped.
- `dotnet test --solution Learning.slnx`: 29 passed. The re-approved GET snapshots equal the API's responses when the
  data was created (same Ids, text and 7-digit fractional seconds).
- `DevDataTests` fails with "src/Migrations/DevData is out of date" after a stray line in the file; passes once
  restored.
- `docker build -f src/Migrations/Dockerfile .` succeeded.

## Notes

- Auto mode refused `just docker-reset-db` (it deletes the local database), hence the temporary database for the
  first export. The local `Learning` database still has the old `0002` row until it's reset.
- A Schema change that breaks loading (e.g. a new `NOT NULL` column) leaves `docker-reset-db` with an empty database:
  create the data again through the API and export.
