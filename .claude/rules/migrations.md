---
paths:
  - "src/Migrations/**"
---

# Migrations (`src/Migrations/`)

DbUp console app, image `api-migrations` (`Dockerfile`, repo root as context). In Azure it runs as the Container Apps
job `caj-learning-migrate-<env>-eus2`, signed in as the migrate identity (the SQL server's Entra admin), started by
`api-deploy` before each app update.

- `Schema/*.sql` run once each, in name order (journal `dbo.SchemaVersions`, by embedded resource name).
- `Permissions/*.sql` run every time (idempotent) and create the app identity's database user
  (`CREATE USER … WITH SID = <client ID>, TYPE = E`) with `db_datareader` + `db_datawriter` only (no DDL): no Graph
  permissions, no manual SQL step.
- Config: `ConnectionStrings:Database`, `EnsureDatabase` (local only), `AppIdentity:Name` / `AppIdentity:ClientId`
  (Azure only; without them the permissions step is skipped).

## Rules

- **Never edit or rename a `Schema` script that has run anywhere**: the journal records it by name. Add a new numbered
  script instead.
- Migrations only go forward: a rolled-back app must still work with the newer schema.
- A managed identity's database user uses its **client ID**, not its object ID.
