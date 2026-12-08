---
paths:
  - "src/Migrations/**"
---

# Migrations (`src/Migrations/`)

DbUp console app, image `api-migrations` (`Dockerfile`, repo root as context). In Azure it runs as the Container Apps
job `caj-learning-migrate-<env>-eus2`, signed in as the migrate identity (the SQL server's Entra admin), started by
`api-deploy` before each app update.

- `Schema/*.sql` run once each, in name order (journal `dbo.SchemaVersions`, by embedded resource name).
- `Permissions/NNNN_<Key>User.sql` run every time (idempotent), each creating the database user of one managed
  identity (`CREATE USER … WITH SID = <client ID>, TYPE = E`) with only the rights it needs (the app:
  `db_datareader` + `db_datawriter`, no DDL; the heartbeat function: `INSERT, SELECT` on `dbo.Heartbeat`): no Graph
  permissions, no manual SQL step. `DatabaseUsers` runs each with `$IdentityName$` / `$IdentityClientId$` from
  `Identities:<Key>:Name` / `ClientId` (the job's `Identities__<Key>__*` in `modules/environment/database.tf`) and
  skips one whose identity isn't set; a script name that doesn't match the pattern fails the run. A new identity: a
  new script and two settings, no code change.
  - **A new identity's user needs the apply before the migration**: `api-build-push` → `api-deploy` usually migrates
    before `terraform-infra` is approved, so the script is skipped ("not set: skipping") and the identity's sign-in
    fails with `Login failed for user '<token-identified principal>'`. Re-run `api-deploy` after the apply.
- `DevData/<schema>.<table>.sql`: local development data, one `INSERT` per row. Loaded (parents first, one
  transaction) only with `LoadDevData` and only into a **new** database (no schema script journaled before this run),
  so an existing local database is never touched: `just docker-reset-db` gets a fresh copy. Exported from a local
  database by `just db-export-dev-data` (`ExportDevData=<folder>`; `DevData.ExportAsync`). Also embedded in the
  production image, but never loaded there.
- `DevData` is also what `GetEndpointsTests` (Api.IntegrationTests) snapshots: a new export changes those snapshots.
- `DatabaseSchema`: tables, columns, primary and foreign keys, parents first (DevData's load order).
- Config: `ConnectionStrings:Database`, `EnsureDatabase` and `LoadDevData` (local only, `compose.yaml`),
  `ExportDevData` (`just db-export-dev-data`), `Identities:<Key>:Name` / `ClientId` (Azure only; without them that
  identity's permissions script is skipped).

## Rules

- **Never edit or rename a `Schema` script that has run anywhere**: the journal records it by name. Add a new numbered
  script instead. A script that only inserted data may be **removed** (DbUp ignores journal entries without a script);
  sample data belongs in `DevData`, never in `Schema`, which runs in production.
- Migrations only go forward: a rolled-back app must still work with the newer schema.
- **A schema change also re-exports `DevData`** (README.md, "Dev data"): start from a fresh database on main, migrate,
  create the new data through the API, `just db-export-dev-data`, approve the changed GET snapshots, commit.
  `Migrations.IntegrationTests` (`DevDataTests`) fails until the files are what loading them into the current schema
  and exporting again gives: a script that no longer runs, a new column, a hand edit.
- A managed identity's database user uses its **client ID**, not its object ID.
