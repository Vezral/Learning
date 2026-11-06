# Backlog

Work not started yet, roughly in priority order. When starting one, give it a task file (`README.md`) and remove it
here.

## Next

- **`justfile`** at the repo root for routine local commands, like npm scripts: `up` (`docker compose up -d
  --build`), `down`, `db-reset` (`down -v` + `up`), `logs` (`docker compose logs -f api`). Document installing `just`
  and the recipes in `README.md` (*Running the app locally*).
- **Pin image versions instead of floating tags, with automated update checks.** Floating today:
  `mssql/server:2022-latest` (`compose.yaml`, `tests/Api.IntegrationTests/SqlServerFixture.cs`, keep both on the same
  pin), the .NET images in both Dockerfiles (`sdk:10.0` → `sdk:10.0.403` to match `global.json`, `aspnet:10.0`,
  `runtime:10.0`), the migration job's placeholder `k8se/quickstart-jobs:latest` (`modules/environment/database.tf`)
  and `vmImage: ubuntu-latest` in the pipelines. Not `api:latest` in `modules/app-region` (the deliberate first
  revision). Already pinned: NuGet (`Directory.Packages.props`), the SDK (`global.json`), Terraform providers (lock
  files). For the checks: Dependabot doesn't run on Azure Repos; Renovate does (self-hosted, a scheduled pipeline) and
  covers NuGet with Central Package Management, Dockerfiles, Compose, `global.json` and Terraform, opening a PR per
  update. A lighter alternative is a scheduled pipeline that fails on `dotnet list package --outdated`.
- **Generate the snapshot seed instead of hand-writing `tests/Api.IntegrationTests/Seed.sql`**: a script that scans
  every table in the test database (`INFORMATION_SCHEMA.TABLES`) and writes one seed script per table, with a
  hardcoded exclusion list for system tables (`dbo.SchemaVersions`, the DbUp journal; reuse Respawn's list,
  `ApiFactory._tablesToKeep`). Seeds are inserted in foreign key order (Respawn already clears the database first);
  values stay fixed so the `GetEndpointsTests` snapshots don't change. Open questions: where the rows come from
  (generated sample values vs. a committed source database) and whether it runs on demand or in the test fixture.
- **Roslyn analyzer project for the repo's own rules**, so rules that today live only in `.claude/rules/` fail the
  build instead (`TreatWarningsAsErrors`). A `netstandard2.0` project (e.g. `src/Analyzers`, overriding the root
  `TargetFramework`) referenced by every project as an analyzer (`OutputItemType="Analyzer"`,
  `ReferenceOutputAssembly="false"`, from `Directory.Build.props`), with tests on `Microsoft.CodeAnalysis.Testing`.
  Candidate rules:
  - **No xUnit `Assert` in tests** (Shouldly only, `.claude/rules/tests.md`). Could be done first without a custom
    analyzer: `Microsoft.CodeAnalysis.BannedApiAnalyzers` with `T:Xunit.Assert` in a `BannedSymbols.txt` under
    `tests/`.
  - **No default value for `CancellationToken` parameters** (`.claude/rules/csharp.md` says no analyzer covers it).
- **VNet-integrate the shared Container Apps environments**: `vnet-learning-<region>` in `rg-learning-<region>`, a
  delegated subnet with an NSG, a workload-profiles environment with the Consumption profile; apps stay public. Free,
  but recreates the environment and its apps (quota: one per region).
- **Close the SQL firewall** ("Allow Azure services" admits any Azure IP, any tenant), after VNet integration: a
  **private endpoint** per SQL server (one per environment) in a subnet of `vnet-learning-eastus2`, a
  `privatelink.database.windows.net` private DNS zone linked to the VNet, and public network access disabled on the
  server (~$7–8/month per endpoint plus data; it may live in `rg-learning-<env>-eastus2` while the server stays in
  centralus). **Not a `Microsoft.Sql` service endpoint**: it only reaches servers in the subnet's own region (the
  databases are in centralus, the apps in eastus2). Break-glass from a laptop then needs a temporary public rule or a
  VPN. ACR and state storage stay on public endpoints with Entra auth (private endpoints need ACR Premium and agents
  inside the VNet).


## Later

- **southeastasia** once the subscription allows more Container Apps environments: extend `app_locations`
  (`infra/variables.tf`), `locations` (`infra/modules/environment`) and the regions in `pipelines/api-deploy.yml`.
- **Front Door and ACR geo-replication** (Premium: `acr_sku`, `replica_locations`) once a second region is live.
- **A subscription per environment**: each environment stack gets its own Terraform identity, service connection and
  state container (bootstrap), with subscription scopes instead of resource-group scopes.
- **SQL in eastus2** (`database_location`) if a support request lifts `ProvisioningDisabled`.
- **azurerm instead of azapi for the free-offer database** once `azurerm_mssql_database` supports `useFreeLimit`
  (`removed`/`import`, not a recreate).

## Deferred

- OCI *annotations* (`docker buildx --annotation`) so the commit shows in the ACR portal.
- A push step that fails if the tag already exists (the `.n` counter restarts if the pipeline is recreated).
