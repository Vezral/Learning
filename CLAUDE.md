# CLAUDE.md

Area details are path-scoped rules in `.claude/rules/` (`terraform.md`, `pipelines.md`, `csharp.md`, `api.md`,
`migrations.md`, `functions.md`, `tests.md`, `readme.md`, `justfile.md`), loaded when Claude works on matching files;
put new area-specific instructions there, not here.
The runbook (every manual step, in order) is `infra/README.md`; running the app locally is in `README.md`.

## Goal

Practise **infra-as-code for a production-ready, multi-region web app**. Prefer the production-grade approach over the
quick one, but **prefer what most organisations actually do over "pure automation"**: a rarely changed setting that
is easy in the portal is set up by hand and documented in `infra/README.md`.

- **Terraform manages Azure**: resources, role assignments and the restricted identities (with their service
  connections).
- **Azure DevOps is set up by hand, once**: pipelines (from `pipelines/`), environments, approvals, and the
  Terraform identity's `sc-learning-terraform` connection. Revisit only if this grows to many repos/teams.
- **Pipeline logic and values live in YAML**; Azure values go in committed variable templates (`pipelines/vars/`).
- **Identities are split by privilege:**
  - **Highest-level → click-ops**: the admin group and the Terraform identity (Contributor on the subscription).
    Terraform only references them by object ID.
  - **Restricted → Terraform**: narrowly scoped identities the Terraform identity may grant (any role except a
    deny-list), e.g. the build identity (`AcrPush`) and `sc-learning-build`. Storage data roles (on the deny-list,
    as they could reach the state store) only inside the resource groups bootstrap vends.
  - **One identity and service connection per job and environment, named after the job** (`sc-learning-build`,
    `sc-learning-deploy-<env>`). Each app runs as its own managed identity (`id-learning-app-<env>`,
    `id-learning-heartbeat-<env>`), which also pulls its image or reads its host storage.
- **`infra` and the environment stacks run through Azure Pipelines** (`terraform-infra`) so every apply leaves a
  history; local runs are break-glass. **`bootstrap` is always applied locally** by the admin group.
- No long-lived secrets (OIDC, managed identities), least privilege, access through **groups**, never a named user.
  Remote state in Azure Storage with Entra ID auth.

## Regions and environments

- **Every regional resource is designed for multi-region; only eastus2 is deployed.** Adding a region means extending
  lists, not restructuring code.
- **A resource group's name says whether it is regional**: `rg-learning-<env>-<region>` / `rg-learning-<region>` hold
  only that region's resources; `rg-learning`, `rg-learning-tfstate`, `rg-learning-<env>` are global (eastus2).
- `eastus2`: all global resources (state, identities, the shared Basic ACR) and the apps. `centralus`: the databases
  (SQL can't be created in eastus2 on this subscription). `southeastasia`: planned, blocked by quota.
- **One subscription only** (free trial): shared, dev and prod live in it, isolated by resource group, all applied by
  `sc-learning-terraform`. Ideally each would be its own subscription with its own Terraform identity.
- dev and prod each have their own state, `terraform-infra-<env>` approval, deploy identity, Container App and
  heartbeat function app (eastus2, both scale to zero), Service Bus namespace (Basic, Entra ID only) and Azure SQL
  free-offer database. They **share** one
  Container Apps environment and Log Analytics workspace per region (quota) and one ACR: build once, deploy the same
  `<YYYYMMDD>.<n>` tag (or function zip) to dev, then to prod after approval.

## Layout

- `src/Api/` — ASP.NET Core (.NET 10) API, by feature. `src/Migrations/` — DbUp schema migrations (own image) and
  local dev data (`DevData/`).
  `src/Analyzers/` — the repo's own Roslyn rules, run in every project's build. `src/Functions/<App>/` — Azure
  Functions apps (.NET isolated worker, Flex Consumption): `Heartbeat` writes a row to `dbo.Heartbeat` daily, and for
  each message the API's `POST /heartbeats` puts on a Service Bus queue.
- `tests/` — xUnit v3: `Api.Tests` (unit), `Api.IntegrationTests`, `Migrations.IntegrationTests` and
  `Heartbeat.IntegrationTests` (real SQL Server via Testcontainers, shared fixture in the `Testing.SqlServer`
  library); one project per kind and `src/` project. `global.json` pins the SDK (10.0.403, `latestFeature`; the
  pipeline installs it) and selects Microsoft.Testing.Platform for `dotnet test`.
- `infra/bootstrap/` — state store, the Terraform identity's roles, and the vended `rg-learning-<env>-<region>` groups
  (resource-group vending: the platform layer of a one-subscription setup). `infra/` — shared platform (ACR, build
  identity, Container Apps environments and their Log Analytics workspaces, where Application Insights also
  stores). `infra/environments/<env>/` → `infra/modules/environment` → `modules/app-region`.
- `pipelines/` — `terraform-infra`, `api-build-push`, `api-deploy`, `heartbeat-build-deploy`; `templates/`; `vars/`.
- `justfile` — local commands, grouped by what they act on (`docker-*`, `db-*`, `heartbeat-*`).
- `compose.yaml` — local stack: SQL Server (`sql-data` volume, `sa` password from the gitignored `.env`), Azurite (the
  functions' host storage), the Service Bus emulator (queues in `compose/servicebus-emulator.json`, stored in that
  SQL Server), one-off `migrations`, `api` on http://localhost:9000 (HTTP only). `compose.debug.yaml` +
  *Containers: .NET Launch* debug the API container. Functions run outside it with Core Tools (`func`), debugged
  with *Attach to .NET Functions*.
- `Directory.Build.props` — shared .NET properties (target framework, nullable, implicit usings, code style enforced
  on build, warnings as errors). `Directory.Packages.props` — every package version (Central Package Management).
  The Dockerfiles copy both before `dotnet restore`.
- `.editorconfig` — code style for editors, `dotnet format` and the build. `.vscode/settings.json` mirrors its final
  newline / trailing whitespace / EOL settings for VS Code's formatters.

## Tasks

- **Live:** bootstrap, the shared platform, dev and prod (Task CRUD on Azure SQL, and the daily heartbeat function),
  all applied and deployed by the pipelines. **In progress:** task 013, heartbeats through a Service Bus queue.
- **When starting, continuing or checking the progress of a task**, read `docs/tasks/`: `backlog.md` (not started),
  `NNN-<slug>.md` (one per task, with its status) and `README.md` (how to start and finish one, with the template).
  Otherwise don't load them.

## Gotchas

- **Any build warning fails the build** (`TreatWarningsAsErrors`), including code style and new NuGet
  vulnerabilities; details in `.claude/rules/csharp.md`.
- **Git Bash on Windows** rewrites arguments starting with `/` (`az … --scope /subscriptions/…`): prefix with
  `MSYS_NO_PATHCONV=1`.
