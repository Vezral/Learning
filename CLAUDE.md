# CLAUDE.md

## Goal

This repo is for practising **infra-as-code for a production-ready, multi-region web app**. Prefer the production-grade
approach over the quick one, but **prefer what most organisations actually do over "pure automation"**. A one-off
setting that is rarely changed and easy to do in the portal is set up by hand and documented, not automated for its own
sake.

- **Terraform manages Azure**: resources, role assignments and the restricted identities.
- **Azure DevOps is mostly set up by hand, once.** Pipelines (registered from the YAML in `pipelines/`), environments,
  approvals and checks, and the Terraform identity's own `sc-learning-terraform` connection are created in the portal
  by following `infra/README.md`.
- **Exception: a restricted identity's service connection is created by Terraform** (`infra/devops.tf`,
  `infra/modules/environment`; `azuredevops` provider) together with the identity and its federated credential. The connection's issuer/subject feed the
  credential directly, so one apply sets up the whole trust with no manual hand-off. The Terraform identity is only
  an *Endpoint Creator* in Azure DevOps. Pipeline permissions on those connections are still granted by hand
  (*Permit* on first run).
- **Why pipelines, environments and approvals are not in Terraform:** they change rarely, and whatever applies them
  can edit approvals, including prod's. Automating them would need its own gated pipeline, identity and state (the
  platform-team "devops stack" pattern). Not worth it for one repo; revisit only if this grows to many repos/teams.
- **Pipeline logic and pipeline values live in YAML.** Values that come from Azure (state store names, ACR name,
  service connection names and ID) go in committed **variable templates** in `pipelines/vars/` (`shared.yml`, and
  `dev.yml` / `prod.yml` per environment). They are copied by hand from `terraform output` or the portal and
  reviewed in PRs. Unlike variable groups, they are available at compile time (`${{ variables.x }}`), so they can
  set `azureSubscription` and `environment`. Variable groups are only for secrets (none today).
- **Identities, groups and secrets are split by privilege:**
  - **Highest-level → click-ops.** The admin group and the Terraform pipeline identity (`sc-learning-terraform`,
    with Contributor on the subscription from the service connection wizard) and their Azure DevOps memberships sit
    at the bootstrap level. Terraform only *references* them (object IDs in tfvars). Bootstrap grants them state
    access and the Terraform identity's Role Based Access Control Administrator role.
  - **Restricted → Terraform.** Narrowly scoped identities that the Terraform identity is allowed to grant are
    created by the `infra` and environment stacks, e.g. the build identity (`AcrPush` on the ACR), its federated credential and its
    `sc-learning-build` service connection. The Terraform identity can assign any role except a deny-list
    (`denied_roles` in `infra/bootstrap/terraform-identity.tf`: privileged administrator roles and storage roles that
    could reach the state store), so it can never create something more privileged than itself.
  - **One identity and service connection per job and environment, named after the job, not the resource**
    (`sc-learning-build` pushes images; `sc-learning-deploy-dev` / `-prod` deploy Container Apps). Container
    Apps pull images with their own managed identity (`AcrPull`), not a service connection.
- Every manual step is documented in `infra/README.md`, in the order it has to be done.
- **`infra` and the environment stacks run through Azure Pipelines** (`terraform-infra`) so every apply leaves a
  history (pipeline runs + Environment deployments). Local runs are break-glass only.
- **`bootstrap` holds only the state store and the Terraform identity's own permissions** (state access, Role Based
  Access Control Administrator with the deny-list). Every other resource group and role assignment is in the shared
  platform stack (`infra`) or an environment stack (`infra/environments/<env>`).
- **`bootstrap` is always applied locally** by a member of the admin group, never by a pipeline: it holds the state
  store and the Terraform identity's access to it, so the identity must not apply it.
- **No management locks.** The state store is protected by `prevent_destroy`, blob versioning and soft delete; a
  `CanNotDelete` lock also blocked changing role assignments on it.
- No long-lived secrets: workload identity federation (OIDC) and managed identities; least-privilege role assignments.
- Grant people access through **Entra groups** (or Azure DevOps groups), never by referencing a specific user.
- Remote Terraform state in Azure Storage (Entra ID auth, no access keys).

## Regions

- **Design every regional resource for multi-region; only the current deployment targets eastus2.** Regional
  resources take a list of regions (`for_each` over `locations`, per-region resource groups, short region codes in
  names with a length limit, per-region deployment jobs and `app-<env>-<region>` environments), even while that list
  holds only `eastus2`. Adding a region should mean extending the lists, not restructuring code. Global resources
  (identities, ACR, state) stay single-region in eastus2.
- **A resource group's name says whether it is global or regional.** Regional resource groups end with the region
  (`rg-learning-<env>-<region>`, or `rg-learning-<region>` for regional resources shared by every environment) and
  hold only that region's resources. A resource group **without a region suffix
  is global/shared** (`rg-learning`, `rg-learning-tfstate`, `rg-learning-<env>`): it lives in eastus2 and holds
  resources that serve every region (identities, ACR, state). Never put a global resource in a regional resource
  group, so removing a region never takes the other regions' dependencies with it.
- `eastus2` — primary region for **all global/shared resources** (state store, identities, resource-group metadata,
  the single shared Basic ACR).
- `southeastasia` — secondary region, **not used yet**: the free trial allows few Container Apps environments in
  total (see *Environments*). When added, apps there pull images cross-region from eastus2.
- `centralus` — **the databases** (`rg-learning-<env>-centralus`): the free-trial subscription can't create Azure SQL
  servers in eastus2 (`ProvisioningDisabled`; also eastus, northcentralus, southcentralus, westcentralus, westus2), so
  the eastus2 apps reach them cross-region. Move them to eastus2 (`database_location`) if a support request lifts the
  restriction.

## Environments

- **Ideally each layer has its own subscription** (`learning-shared`, `learning-dev`, `learning-prod`), each applied
  by its own Terraform identity (`sc-learning-terraform` for shared, `sc-learning-terraform-dev` /
  `sc-learning-terraform-prod` for the environments) with roles on its subscription only, so the prod identity
  cannot touch dev and vice versa.
- **But only one subscription is available** (Azure free trial). Everything (shared resources, dev and prod) lives in
  it, and environments are isolated by **resource group**. So we **reuse `sc-learning-terraform` wherever it makes
  more sense than splitting into `sc-learning-terraform-dev` / `-prod`**, which today means the environment stacks
  too. Per-environment Terraform identities in one subscription would need a bootstrap change (state access and
  Contributor are on the deny-list) and RG-scoped grants for little real isolation. Role assignment conditions (ABAC)
  can't limit Contributor by resource-group name either.
- What does separate dev and prod: their own state (`learning-<env>.tfstate`), their own `terraform-infra-<env>`
  approval environment, and their own deploy identity (`sc-learning-deploy-<env>`, Container Apps Contributor on
  that environment's resource groups, plus on the shared Container Apps environment for its join check).
- **Shared** resource groups: `rg-learning-tfstate` (state store, bootstrap), `rg-learning` (the shared ACR,
  `infra`) and per app region `rg-learning-<region>` (the shared Container Apps environment, `infra`).
- **dev** and **prod**, each with a Container App in **eastus2 only for now**, in their own resource groups
  (`rg-learning-<env>-<region>`), plus a global `rg-learning-<env>` for the environment's identities, all created by
  the environment's own stack (`infra/environments/<env>`). Both scale to
  zero when idle.
- **One Container Apps environment per region, shared by dev and prod** (`cae-learning-<eus2|sea>` with its Log
  Analytics workspace in `rg-learning-<region>`, `infra/container-apps.tf`). The free-trial subscription allows
  **one managed environment per region** (`ManagedEnvironmentCount` limit 1,
  `MaxNumberOfRegionalEnvironmentsInSubExceeded`) and few in total (`MaxNumberOfGlobalEnvironmentsInSubExceeded`),
  so dev and prod can't each have their own. Their apps, identities and resource groups stay separate, but they
  share the environment's logs. The target is one per environment and region (back in `infra/modules/app-region`,
  in that environment's subscription). southeastasia is out for now. To add it, extend `app_locations`
  (`infra/variables.tf`), `locations` (`infra/modules/environment`) and the regions in `pipelines/api-deploy.yml`.
- One shared ACR (`rg-learning`, eastus2) for all environments: build once, deploy the same immutable
  `<YYYYMMDD>.<n>` tag to dev, then to prod after approval. No geo-replication, no global front door.
- `terraform-infra-<env>` and `app-<env>-<region>` Azure DevOps environments (created by hand) for gates and
  deployment history. The prod deploy approval is on `app-prod-eastus2` (with a second region, only there: one
  approval per release, the other region follows it).
- Moving to a subscription per environment: give each environment stack its own Terraform identity, service
  connection and state container (bootstrap), and swap resource-group scopes for subscription scopes.

## Layout

- `Api/` — ASP.NET Core (.NET 10) API, organised by feature: `Features/<Feature>/` (endpoints, entities and their
  `IEntityTypeConfiguration`, which `AppDbContext` picks up with `ApplyConfigurationsFromAssembly`; e.g.
  `Features/Tasks/` for Task CRUD at `/tasks`), `Infrastructure/` (EF Core for data access only: `AppDbContext`, no
  EF migrations; endpoints take `IAppDbContext`, registered with every other class/`I<Class>` pair by a Scrutor scan
  in `Program.cs`) and `Common/` (shared helpers, e.g. `SqlServerGuid` for IDs in SQL Server's sort order).
  `Api/Dockerfile` builds with the repo root as context.
- `Directory.Build.props` — properties shared by every project (target framework, nullable, implicit usings, code
  style enforced on build, warnings as errors). Project-specific ones (`UserSecretsId`, SDK, packages) stay in the
  csproj. The Dockerfiles copy it before `dotnet restore`; `api-build-push` triggers on it and on `.editorconfig`.
- `Migrations/` — DbUp console app and its image (`api-migrations`, `Migrations/Dockerfile`). `Schema/*.sql` run
  once each in name order (journal `dbo.SchemaVersions`); `Permissions/*.sql` run every time and create the app
  identity's database user (`WITH SID = <client ID>, TYPE = E`). Config: `ConnectionStrings:Database`,
  `EnsureDatabase` (local only), `AppIdentity:Name` / `AppIdentity:ClientId` (Azure only).
- `compose.yaml` — local development stack: SQL Server (data in the `sql-data` volume, `sa` password from the
  gitignored `.env`), `migrations` (one-off, `EnsureDatabase`) and `api` on http://localhost:9000 (HTTP only, like
  behind the Container Apps ingress). `compose.debug.yaml` adds a Debug build and the host's vsdbg; VS Code's
  *Containers: .NET Launch* runs both files (`compose: up (debug)` task) and attaches to `learning-api-1`.
- `infra/bootstrap/` — state store: storage account, `tfstate` container (pipeline-applied stacks; the Terraform
  identity's access is scoped to it) and `tfstate-bootstrap` container (its own state, admin group only); and the
  Terraform identity's Azure roles (`terraform-identity.tf`). Applied locally only.
- `infra/` — shared platform stack: `rg-learning`, Basic ACR (eastus2), the build identity with its federated
  credential and role assignments, its `sc-learning-build` service connection (`devops.tf`), and per app region
  `rg-learning-<region>` with the shared Container Apps environment and its Log Analytics workspace
  (`container-apps.tf`).
- `infra/environments/dev/`, `infra/environments/prod/` — thin root stacks (own backend key, providers) that call
  `infra/modules/environment` with `env = "<env>"`. They differ only in those two values.
- `infra/modules/environment/` — one environment: global resource group `rg-learning-<env>` (identities) and one
  per region, app identity (`AcrPull` on the shared
  ACR), deploy identity with its federated credential, role assignments and `sc-learning-deploy-<env>`, and
  `app-region` for every region. `database.tf`: in `database_location` (centralus, its own
  `rg-learning-<env>-centralus` when no app runs there) the SQL server (`sql-learning-<env>-cus-<suffix>`, Entra admin
  = migrate identity) and the free-offer database (`sqldb-learning-<env>`, `azapi_resource`); the migrate identity
  (`id-learning-migrate-<env>`, `AcrPull`) and, in the first app region, the migration job
  (`caj-learning-migrate-<env>-eus2`, image owned by `api-deploy`).
- `infra/modules/app-region/` — one region: the API Container App (`ca-learning-api-<env>-<eus2|sea>`) in the
  region's shared Container Apps environment. The image is set once (`api:latest`) and then owned by
  `api-deploy` (`ignore_changes`). `ConnectionStrings__Database` (app identity, no secret) is set as an environment
  variable.
- `pipelines/api-build-push.yml` — builds and pushes the API and migrator images (`api` and `api-migrations`,
  `:<YYYYMMDD>.<n>` + `latest`) to the shared ACR when image inputs change on `main` (`Api/`, `Migrations/`,
  `.dockerignore`, `.editorconfig`, `Directory.Build.props`, `Learning.slnx`, `api-build-push.yml`,
  `pipelines/vars/`); include-list trigger. The tag is the run's default build number (`$(Build.BuildNumber)`, no
  `name:` override). Pipeline YAML files are named after their Azure DevOps pipeline.
- `pipelines/terraform-infra.yml` — Plan → approval → Apply for `infra` (`shared`), then dev, then prod, each
  through `pipelines/templates/terraform.yml`. A stack is planned only after the previous one was applied or had no
  changes.
- `pipelines/api-deploy.yml` — triggered by `api-build-push` on `main`: deploys its tag to dev, then to prod
  after approval (one region per stage for now; a later region is deployed `after` eastus2). Per environment, a
  `Migrate` job first sets `api-migrations:<tag>` on the migration job, starts it and waits; then every region runs
  `az containerapp update` and a smoke test (`/tasks`) against the new revision
  (`pipelines/templates/app-deploy.yml`). A manual run with an older build rolls the app back (migrations only go
  forward).
- `pipelines/vars/shared.yml` — variable template with the shared resources' names and IDs, used by every pipeline.
  `pipelines/vars/dev.yml` / `prod.yml` hold per-environment values (prefixed with the env name, because all are
  included at pipeline level).

See `infra/README.md` for the runbook.

## Status

- **Done and verified (2026-10-30):** rebuilt from scratch by following `infra/README.md` steps 1–4, with bootstrap
  reduced to the state store and the Terraform identity's permissions.
  - Bootstrap applied locally; state in `stlearningtfstate4v5k48` (`tfstate-bootstrap` container for bootstrap,
    `tfstate` for `infra`). The Terraform identity has Role Based Access Control Administrator with the deny-list
    condition and blob access to the `tfstate` container only.
  - `terraform-infra` (Plan → approval → Apply) creates `rg-learning`, the shared Basic ACR `acrlearningh3o3kt`, the
    build identity, its federated credential and role assignments, and `sc-learning-build` in one apply.
  - `api-build-push` builds and pushes `api:<YYYYMMDD>.<n>` + `latest` with OCI labels (revision, source, version,
    created).
  - `pipelines/vars/shared.yml` holds the real values.
- **Done and verified (2026-10-30): dev and prod on Azure Container Apps (eastus2).**
  - `terraform-infra` runs shared → dev → prod, each with its own approval. Shared creates `rg-learning-eastus2`
    with the shared `cae-learning-eus2` and `log-learning-eus2`. Dev and prod each create `rg-learning-<env>`
    (identities), `rg-learning-<env>-eastus2` with `ca-learning-api-<env>-eus2`, and `sc-learning-deploy-<env>`.
  - `api-deploy` deploys each `api-build-push` tag to dev, then to prod after approval; the endpoints answer.
  - History: per-environment Container Apps environments hit the free-trial quota
    (`MaxNumberOfRegionalEnvironmentsInSubExceeded`), hence the shared one. Dev's own environment was deleted by hand
    and removed from state (`terraform state rm`).
- **Done and verified (2026-11-04): Task CRUD API on Azure SQL, dev and prod.**
  - `terraform-infra` creates per environment the free-offer database in `rg-learning-<env>-centralus`, the migrate
    identity and the migration job; `api-deploy` runs the migrations (job execution polled to `Succeeded`), then
    deploys the app, and the `/tasks` smoke test passes. `POST` and `GET /tasks` work against dev.
  - So these hold in Azure: the free offer via azapi, Entra admin = the migrate identity's client ID, the app's
    database user from `CREATE USER … WITH SID … TYPE = E`, managed-identity sign-in from eastus2 to centralus.
  - Decisions: **DbUp** as a **Container Apps job** per environment (`caj-learning-migrate-<env>-eus2`, image
    `api-migrations:<tag>` built by `api-build-push`, started by `api-deploy` before the app update); the **migrate
    identity is the SQL server's Entra admin** and creates the app's database user (no Graph permissions, no manual
    SQL step); the API uses **EF Core without EF migrations**. Network: "Allow Azure services" until VNet
    integration.
  - History: the first dev Apply failed creating the SQL server in eastus2 (`ProvisioningDisabled` for this
    subscription), so the databases are in centralus (nearest region where the Microsoft.Sql capabilities API says
    `Available`); the apps and migration jobs stay in eastus2.
  - Local development runs in Docker Compose (sql → migrations → api, data in the `sql-data` volume); *Containers:
    .NET Launch* debugs the API container.
- **Done (2026-11-06): `.editorconfig`** at the repo root: LF/UTF-8 (CRLF for `.bat`/`.cmd`/`.ps1`, as in
  `.gitattributes`), 4-space indent (2 for Terraform, as `terraform fmt` requires), and C# conventions matching
  the existing code at `warning` (IDE + `dotnet format`, not the build). `dotnet format --verify-no-changes` passes.
- **To do: add a `justfile`** at the repo root for routine local commands, like npm scripts (e.g. `up`:
  `docker compose up -d --build`; `down`; `db-reset`: `down -v` + `up`; `logs`: `docker compose logs -f api`).
  Document installing `just` and the recipes in `infra/README.md` (*Local development*).
- **Next ideas:** VNet-integrate the shared Container Apps environments (`vnet-learning-<region>` in
  `rg-learning-<region>`, a delegated subnet with an NSG, workload-profiles environment with the Consumption
  profile; apps stay public). Free, but recreates the environment and its apps (quota: one per region). Then close
  the SQL firewall ("Allow Azure services" admits any Azure IP, any tenant): **not with a `Microsoft.Sql` service
  endpoint**, which only reaches servers in the subnet's own region (the databases are in centralus, the apps in
  eastus2), but with a **private endpoint** per SQL server (one per environment) in a subnet of `vnet-learning-eastus2`, a
  `privatelink.database.windows.net` private DNS zone linked to the VNet, and public network access disabled on the
  server (about $7–8/month per endpoint plus data; it may live in `rg-learning-<env>-eastus2` while the server stays in
  centralus). Break-glass access from a laptop then needs a temporary public rule or a VPN. It doesn't
  change ACR or state storage, which stay on public endpoints with Entra auth (private endpoints need ACR Premium and
  agents inside the VNet). southeastasia once the subscription allows more Container Apps environments (extend
  `app_locations`, `locations` and the `api-deploy` regions); a global entry point (Front Door) and ACR
  geo-replication (Premium) when a second region is live.
- **Deferred ideas:** OCI *annotations* (`docker buildx --annotation`) so the commit shows in the ACR portal; a push
  step that fails if the tag already exists (the `.n` counter restarts if the pipeline is recreated).

## Gotchas

- **Resource providers are registered explicitly** (`resource_provider_registrations = "none"` +
  `resource_providers_to_register` in each stack's `providers.tf`). New resource types need their provider added
  (the environment stacks register `Microsoft.App`, `Microsoft.ManagedIdentity` and `Microsoft.Sql`).
- **The SQL free offer needs `azapi`** (`useFreeLimit` isn't in azurerm 4.81's `azurerm_mssql_database`). Switch to
  azurerm once it supports it (moving needs a `removed`/`import`, not a recreate).
- **Container Apps Contributor doesn't cover jobs** (`Microsoft.App/jobs/*`). The deploy identity has *Container Apps
  Jobs Contributor* on the migration job only, and *Managed Identity Operator* on the migrate identity.
- **An Entra admin or database user for a managed identity uses its client ID**, not its principal (object) ID.
- **Never edit or rename a `Migrations/Schema` script that has run**: the journal records it by resource name; add a
  new numbered script instead.
- **The migration job starts from a public placeholder image**, so the dev/prod stacks don't need
  `api-migrations` in the ACR; `api-deploy` sets the real image before each run.
- **The environment stacks get the ACR name as `TF_VAR_acr_name`** from `acrName` in `pipelines/vars/shared.yml`
  (`tfVars` parameter of the Terraform templates). Locally, pass `-var acr_name=…`.
- **Container App names are at most 32 characters**, so they use short region codes (`eus2`, `sea`;
  `local.location_short` in `infra/modules/environment`). A new region needs a code there.
- **The apps' first revision pulls `api:latest`**, so the ACR needs that image before the dev/prod stacks are first
  applied (on a rebuild: run `api-build-push` before approving the dev Apply).
- **The Terraform identity's role deny-list** (`denied_roles` in `infra/bootstrap/terraform-identity.tf`) is what
  keeps `infra` from granting privileged or state-store roles. Any other role (e.g. `AcrPull`) needs no bootstrap
  change. Before granting a role that can read secrets or keys, check whether it reaches the state store; if it does,
  add it to the list (a bootstrap change, applied locally).
- **Each stack sets its own state `container_name` and `key` in its backend block.** `backend.hcl` and the pipeline
  pass only the resource group and storage account; a `container_name` there would override the stack's own.
- **Names and IDs in `pipelines/vars/shared.yml` must match what was created by hand or by Terraform.** After a
  rebuild, the state storage account and ACR get new random suffixes and the service connection a new ID: update the
  file and commit it.
- **Create an Azure DevOps environment and its approval before the first pipeline run that uses it.** A deployment
  job auto-creates a missing environment *without* checks, so the first Apply would run unapproved.
- **Don't use `succeeded()` in a stage condition after a stage that may be skipped.** For stages it checks the whole
  upstream graph, so a skipped `Apply_shared` (no changes) also skipped `Apply_dev` / `Apply_prod`. Check
  `dependencies.<stage>.result` explicitly (`pipelines/templates/terraform.yml`).
- **Image labels aren't shown in the ACR portal** (they live in the config blob, not the manifest). Read them with
  `docker buildx imagetools inspect <acr>.azurecr.io/api:<tag> --format '{{json .Image.Config.Labels}}'`.
- **`az` errors with "Resource group 'learn-…' could not be found"**: a stale CLI default group from a Learn sandbox.
  Fix with `az config unset defaults.group`.
- **Git Bash on Windows** rewrites arguments starting with `/` (e.g. `az … --scope /subscriptions/…`). Prefix such
  commands with `MSYS_NO_PATHCONV=1`.
- Line endings are LF everywhere (`.gitattributes`); pipelines and Docker builds run on Linux.
- **Code style is in `.editorconfig`**; check it with `dotnet format Learning.slnx --verify-no-changes` (or fix with
  `dotnet format Learning.slnx`). The build enforces it too (`EnforceCodeStyleInBuild` and `TreatWarningsAsErrors`
  in `Directory.Build.props`), so a style `warning` fails `dotnet build` and the Docker images. So does any compiler
  or NuGet warning, including a newly published vulnerability in a package (`NU1901`–`NU1904`): fix it by updating or
  pinning the package, as for `System.Security.Cryptography.Pkcs`.
- **No default value for `CancellationToken` parameters** (`CancellationToken cancellationToken = default`): every
  caller passes one, so a forgotten token is a compile error rather than a request that can't be cancelled. No
  analyzer rule covers this (CA2016 only flags a token that isn't passed on), so check it by hand. Interfaces over
  framework types (e.g. `IAppDbContext.SaveChangesAsync`) drop the default too; the framework method still
  implements them.
- **`.editorconfig` rules are never `suggestion`:** either `warning` (enforced; `dotnet format` fixes or reports it)
  or `silent` (only offered as a refactoring). A suggestion is neither enforced nor quiet.
