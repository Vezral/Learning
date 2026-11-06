# 003: Task CRUD API on Azure SQL

- **Started:** 2026-10-30
- **Status:** done (2026-11-04)

## Goal

A first real feature: Task CRUD at `/tasks`, backed by an Azure SQL database per environment, with schema
migrations run by the deploy pipeline and no secrets.

## Decisions

- **DbUp, as a Container Apps job per environment** (`caj-learning-migrate-<env>-eus2`, image
  `api-migrations:<tag>` from `api-build-push`), started by `api-deploy` before the app update. Migrations only go
  forward.
- **The migrate identity is the SQL server's Entra admin** and creates the app's database user
  (`CREATE USER … WITH SID = <client ID>, TYPE = E`): no Graph permissions, no manual SQL step.
- **EF Core without EF migrations** in the API; the schema comes from `Migrations/Schema`.
- **Free-offer database via `azapi`** (`useFreeLimit` isn't in azurerm 4.81).
- **Databases in centralus**: SQL servers can't be created in eastus2 on this subscription (`ProvisioningDisabled`);
  centralus is the nearest region the Microsoft.Sql capabilities API reports as `Available`. Apps and jobs stay in
  eastus2.
- **Network: "Allow Azure services"** until VNet integration (see `backlog.md`).
- **IDs in SQL Server sort order** (`SqlServerGuid`), so inserts append to the clustered index.
- **Local development in Docker Compose** (sql → migrations → api), debuggable with *Containers: .NET Launch*.

## Steps

- [x] `Api/Features/Tasks` endpoints, `AppDbContext`, Scrutor registration
- [x] `Migrations/` DbUp app and image; `api-build-push` builds both images
- [x] `database.tf`: SQL server, free-offer database, migrate identity, migration job
- [x] `api-deploy`: `Migrate` job (set image, start, poll to `Succeeded`), then app update and `/tasks` smoke test
- [x] Move the databases to centralus after the first dev Apply failed

## Verification

`terraform-infra` created the database, migrate identity and job per environment; `api-deploy` ran the migrations
(execution `Succeeded`), deployed the app, and the `/tasks` smoke test passed in dev and prod. `POST` and
`GET /tasks` worked against dev. Confirmed in Azure: free offer via azapi, Entra admin = the migrate identity's client
ID, the app's database user via `TYPE = E`, managed-identity sign-in from eastus2 to centralus.

## Notes

- A managed identity's Entra admin or database user uses its client ID, not its object ID.
- Container Apps Contributor doesn't cover jobs: the deploy identity needed *Container Apps Jobs Contributor* and
  *Managed Identity Operator*.
