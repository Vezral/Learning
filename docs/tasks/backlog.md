# Backlog

Work not started yet, roughly in priority order. When starting one, give it a task file (`README.md`) and remove it
here.

## Next

- **Pin image versions instead of floating tags, with automated update checks.** Floating today:
  `mssql/server:2022-latest` (`compose.yaml` and both `tests/*.IntegrationTests/Fixtures/SqlServerFixture.cs`, keep all
  on the same pin), the .NET images in both Dockerfiles (`sdk:10.0` → `sdk:10.0.403` to match `global.json`,
  `aspnet:10.0`, `runtime:10.0`), the migration job's placeholder `k8se/quickstart-jobs:latest`
  (`modules/environment/database.tf`) and `vmImage: ubuntu-latest` in the pipelines. Not `api:latest` in
  `modules/app-region` (the deliberate first revision). Already pinned: NuGet (`Directory.Packages.props`), the SDK
  (`global.json`), Terraform providers (lock files). For the checks: Dependabot doesn't run on Azure Repos; Renovate
  does (self-hosted, a scheduled pipeline) and covers NuGet with Central Package Management, Dockerfiles, Compose,
  `global.json` and Terraform, opening a PR per update. A lighter alternative is a scheduled pipeline that fails on
  `dotnet list package --outdated`.
- **Generate `GetEndpointsTests._urls` instead of hand-listing a URL per GET endpoint**: build each URL from the
  endpoint's route pattern (`RouteEndpoint.RoutePattern`, already enumerated by `EveryGetEndpointHasAUrl`), filling
  route parameters from the dev data (`src/Migrations/DevData`, fixed values), so a new GET endpoint gets a snapshot
  without editing the test. The hard part is knowing which table a parameter refers to: by convention (the route
  group's entity, e.g. `/tasks/{id}` → `TaskItem` → `dbo.Task` via the EF model, then the first row's key), by
  endpoint metadata, or by querying the loaded database. Open questions: nested routes (`/users/{userId}/tasks/{id}`),
  non-key parameters and query strings, and whether a small override dictionary stays for exceptions.
  `EveryGetEndpointHasAUrl` becomes unnecessary unless overrides remain.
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
