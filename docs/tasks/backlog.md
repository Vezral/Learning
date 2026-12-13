# Backlog

Work not started yet, roughly in priority order. When starting one, give it a task file (`README.md`) and remove it
here.

## Next

- **Pin image versions instead of floating tags, with automated update checks.** Floating today:
  `mssql/server:2022-latest` (`compose.yaml` and `tests/Testing.SqlServer/SqlServerFixture.cs`, keep both on the same
  pin), `azure-storage/azurite` (no tag, `compose.yaml`), the .NET images in both Dockerfiles (`sdk:10.0` →
  `sdk:10.0.403` to match `global.json`, `aspnet:10.0`, `runtime:10.0`), the migration job's placeholder
  `k8se/quickstart-jobs:latest` (`modules/environment/database.tf`) and `vmImage: ubuntu-latest` in the pipelines. Not `api:latest` in
  `modules/app-region` (the deliberate first revision). Already pinned: NuGet (`Directory.Packages.props`), the SDK
  (`global.json`), Terraform providers (lock files), the Service Bus emulator (`compose.yaml` and
  `ServiceBusApiFactory`, keep both on the same pin). For the checks: Dependabot doesn't run on Azure Repos; Renovate
  does (self-hosted, a scheduled pipeline) and covers NuGet with Central Package Management, Dockerfiles, Compose,
  `global.json` and Terraform, opening a PR per update. A lighter alternative is a scheduled pipeline that fails on
  `dotnet list package --outdated`.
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
- **OpenTelemetry for the API**, like the heartbeat function (task 012). Today it only writes console text
  (`ContainerAppConsoleLogs_CL`, one row per line, so a multi-line entry is split and unordered): no requests,
  dependencies or traces. `Azure.Monitor.OpenTelemetry.AspNetCore` (`AddOpenTelemetry().UseAzureMonitor()` with a
  `ManagedIdentityCredential` for the app identity: ASP.NET Core, HttpClient and SqlClient instrumentation), only when
  `APPLICATIONINSIGHTS_CONNECTION_STRING` is set; in `modules/environment`, `appi-learning-api-<env>-eus2` on the
  regional workspace with local auth disabled, Monitoring Metrics Publisher for the app identity, and the connection
  string plus `AZURE_CLIENT_ID` as Container App environment variables (`modules/app-region`). Check that EF Core's
  SQL shows as `dependencies` under each request (Application map), and that one regional Application Insights per
  environment suits a second region. Also consider the JSON console formatter (`Logging__Console__FormatterName=json`)
  so the console logs left over are one row per entry.
- **Protect the state store from the Terraform identity's Contributor role** (found in task 012): the deny-list keeps
  Storage data roles from it, but Contributor still allows `Microsoft.Storage/storageAccounts/write` and `listKeys`
  (re-enable shared-key access on the state account and read `tfstate-bootstrap` with the key) and `moveResources`
  (move the account into a vended group, where it may grant itself Storage Blob Data Owner). Both need a compromised
  pipeline plus an approved apply. Fix: Azure Policy denies on `allowSharedKeyAccess` and on resource moves for
  `rg-learning-tfstate` (bootstrap), or the state in its own subscription.

## Later

- **Microsoft.Data.SqlClient 7** (with `Microsoft.Data.SqlClient.Extensions.Azure` for Entra ID auth), then the latest
  Azure.Identity, Azure.Messaging.ServiceBus and Microsoft.Extensions.Azure, held back today by SqlClient 6.1's
  Azure.Identity 1.17 (`CS0433`, task 013).

- **Let the heartbeat functions' first attempt wait out the database resuming**: while the free-offer database resumes
  (~1 minute), SqlClient's 15 s default connect timeout fails the timer twice a day before its third attempt succeeds,
  and the queue function three deliveries (Service Bus redelivers at once, so 4 of the 10 deliveries before
  dead-lettering; task 013). `Connect Timeout=60` (or more) in their connection string (`modules/environment`) would
  likely make the first attempt succeed, drop the daily failures and exceptions from Application Insights, and widen
  the queue's margin; the retries stay for longer resumes.

- **southeastasia** once the subscription allows more Container Apps environments: extend `app_locations`
  (`infra/variables.tf`), `locations` (`infra/modules/environment`) and the regions in `pipelines/api-deploy.yml`.
- **Front Door and ACR geo-replication** (Premium: `acr_sku`, `replica_locations`) once a second region is live.
- **A subscription per environment**: each environment stack gets its own Terraform identity, service connection and
  state container (bootstrap), with subscription scopes instead of resource-group scopes.
- **SQL in eastus2** (`database_location`) if a support request lifts `ProvisioningDisabled`.
- **azurerm instead of azapi for the free-offer database** once `azurerm_mssql_database` supports `useFreeLimit`
  (`removed`/`import`, not a recreate).
