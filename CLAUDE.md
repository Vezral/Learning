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
- **Exception: a restricted identity's service connection is created by Terraform** (`infra/devops.tf`, `azuredevops`
  provider) together with the identity and its federated credential. The connection's issuer/subject feed the
  credential directly, so one apply sets up the whole trust with no manual hand-off. The Terraform identity is only
  an *Endpoint Creator* in Azure DevOps. Pipeline permissions on those connections are still granted by hand
  (*Permit* on first run).
- **Why pipelines, environments and approvals are not in Terraform:** they change rarely, and whatever applies them
  can edit approvals, including prod's. Automating them would need its own gated pipeline, identity and state (the
  platform-team "devops stack" pattern). Not worth it for one repo; revisit only if this grows to many repos/teams.
- **Pipeline logic and pipeline values live in YAML.** Values that come from Azure (state store names, ACR name,
  service connection names and ID) go in committed **variable templates** in `pipelines/vars/` (`shared.yml` now,
  `test.yml` / `prod.yml` per environment later). They are copied by hand from `terraform output` or the portal and
  reviewed in PRs. Unlike variable groups, they are available at compile time (`${{ variables.x }}`), so they can
  set `azureSubscription` and `environment`. Variable groups are only for secrets (none today).
- **Identities, groups and secrets are split by privilege:**
  - **Highest-level → click-ops.** The admin group and the Terraform pipeline identity (`sc-learning-terraform`) and
    their Azure DevOps memberships sit at the bootstrap level. Terraform only *references* them (object IDs in
    tfvars) and assigns Azure roles to them.
  - **Restricted → Terraform.** Narrowly scoped identities that the Terraform identity is allowed to grant are
    created by the `infra` stack, e.g. the build identity (`AcrPush` on the ACR), its federated credential and its
    `sc-learning-build` service connection. The Terraform identity can only assign the roles allowed by its RBAC
    condition (`infra/bootstrap/terraform-identity.tf`), so it can never create something more privileged than itself.
  - **One identity and service connection per job and environment, named after the job, not the resource**
    (`sc-learning-build` pushes images; later `sc-learning-deploy-test` / `-prod` deploy Container Apps). Container
    Apps pull images with their own managed identity (`AcrPull`), not a service connection.
- Every manual step is documented in `infra/README.md`, in the order it has to be done.
- **`infra` runs through Azure Pipelines** (`terraform-infra`) so every apply leaves a history (pipeline runs +
  Environment deployments). Local `infra` runs are break-glass only.
- **`bootstrap` is always applied locally** by a member of the admin group, never by a pipeline: it holds the state
  store and the Terraform identity's own permissions, so the identity must not apply it.
- No long-lived secrets: workload identity federation (OIDC) and managed identities; least-privilege role assignments.
- Grant people access through **Entra groups** (or Azure DevOps groups), never by referencing a specific user.
- Remote Terraform state in Azure Storage (Entra ID auth, no access keys).

## Regions

- `eastus2` — primary region for **all global/shared resources** (state store, identities, resource-group metadata,
  the single shared Basic ACR).
- `southeastasia` — secondary region. No resources yet; workloads there will pull images cross-region from eastus2.

## Target environments (not built yet — next phase, with Azure Container Apps)

- **Single subscription** (Azure free trial — multiple subscriptions aren't available). Everything — shared resources,
  test and prod — lives in the current subscription; environments are isolated by **resource group**, not subscription.
- **Shared** resource groups: `rg-learning-tfstate` (state store) and `rg-learning` (the shared ACR), both created by
  bootstrap; `infra` reads `rg-learning` with a data source.
- **test** and **prod**, each with Container Apps in **eastus2 and southeastasia**, in their own resource groups
  (e.g. `rg-learning-test-eastus2`, `rg-learning-prod-southeastasia`), created by bootstrap.
- One shared ACR (`rg-learning`, eastus2) for all environments: build once, deploy the same immutable
  `<YYYYMMDD>.<n>` tag to test, then to prod after approval. No geo-replication, no global front door.
- Per-environment Terraform identity (click-ops, bootstrap level) whose roles are scoped to that environment's
  resource groups only — the prod identity cannot touch test and vice versa. Per-environment
  `terraform-infra-<env>` and `app-<env>-<region>` Azure DevOps environments (created by hand) for gates and
  deployment history, and per-environment variable templates (`pipelines/vars/<env>.yml`).
- In a real organisation each environment would usually get its own subscription; the design keeps that move easy
  (swap resource-group scopes for subscription scopes).

## Layout

- `Api/` — ASP.NET Core (.NET 10) API; `Api/Dockerfile` builds with the repo root as context.
- `infra/bootstrap/` — state store, the resource groups the Terraform identity manages (`rg-learning`), and that
  identity's Azure roles, scoped to those groups and to the `tfstate` container. Applied locally only; its own state is
  in the separate `tfstate-bootstrap` container, which only the admin group can reach.
- `infra/` — shared Basic ACR (eastus2), the build identity with its federated credential, and its `sc-learning-build`
  service connection (`devops.tf`).
- `pipelines/api-build-push.yml` — builds and pushes the API image (`api:<YYYYMMDD>.<n>` + `latest`) to the
  shared ACR when image inputs change on `main` (`Api/`, `.dockerignore`, `Learning.slnx`, `api-build-push.yml`,
  `pipelines/vars/`); include-list trigger. The tag is the run's default build number (`$(Build.BuildNumber)`, no
  `name:` override). Pipeline YAML files are named after their Azure DevOps pipeline.
- `pipelines/terraform-infra.yml` — Plan → approval → Apply for `infra` (via `pipelines/templates/`).
- `pipelines/vars/shared.yml` — variable template with the shared resources' names and IDs, used by both pipelines.

See `infra/README.md` for the runbook.

## Status

- **Done and verified (2026-10-30):** rebuilt from scratch by following `infra/README.md` steps 1–4.
  - Bootstrap applied locally; state in `stlearningtfstatebkiu2t`.
  - `terraform-infra` (Plan → approval → Apply) creates the shared Basic ACR `acrlearning7360s7`, the build identity,
    its federated credential and `sc-learning-build` in one apply.
  - `api-build-push` builds and pushes `api:<YYYYMMDD>.<n>` + `latest` with OCI labels (revision, source, version,
    created).
  - `pipelines/vars/shared.yml` holds the real values.
- **Next:** the test/prod phase above — per-environment resource groups and Terraform identities (bootstrap +
  click-ops), Azure Container Apps per environment and region, `terraform-infra` and app pipeline stages per
  environment (`pipelines/vars/<env>.yml`, `sc-learning-deploy-<env>`) with approvals for prod.
- **Deferred ideas:** OCI *annotations* (`docker buildx --annotation`) so the commit shows in the ACR portal; a push
  step that fails if the tag already exists (the `.n` counter restarts if the pipeline is recreated).

## Gotchas

- **Resource providers are registered explicitly** (`resource_provider_registrations = "none"` +
  `resource_providers_to_register` in each stack's `providers.tf`). New resource types need their provider added,
  e.g. `Microsoft.App` and `Microsoft.OperationalInsights` for Container Apps.
- **The Terraform identity's role allow-list** (`assignable_role_ids` in `infra/bootstrap/terraform-identity.tf`)
  limits which roles `infra` can grant. New roles (e.g. `AcrPull`) must be added there first — a bootstrap change,
  applied locally.
- **Each stack sets its own state `container_name` and `key` in its backend block.** `backend.hcl` and the pipeline
  pass only the resource group and storage account; a `container_name` there would override the stack's own.
- **The state storage account's `CanNotDelete` lock also blocks deleting role assignments scoped to it** (409
  `ScopeLocked`). To remove or re-scope one: `az lock delete` the lock, `terraform apply -target=` the assignment,
  then a full apply recreates the lock. Run them as separate applies so the lock isn't recreated in parallel with the
  delete. Creating assignments is not blocked.
- **Names and IDs in `pipelines/vars/shared.yml` must match what was created by hand or by Terraform.** After a
  rebuild, the state storage account and ACR get new random suffixes and the service connection a new ID: update the
  file and commit it.
- **Create an Azure DevOps environment and its approval before the first pipeline run that uses it.** A deployment
  job auto-creates a missing environment *without* checks, so the first Apply would run unapproved.
- **Image labels aren't shown in the ACR portal** (they live in the config blob, not the manifest). Read them with
  `docker buildx imagetools inspect <acr>.azurecr.io/api:<tag> --format '{{json .Image.Config.Labels}}'`.
- **`az` errors with "Resource group 'learn-…' could not be found"**: a stale CLI default group from a Learn sandbox.
  Fix with `az config unset defaults.group`.
- **Git Bash on Windows** rewrites arguments starting with `/` (e.g. `az … --scope /subscriptions/…`). Prefix such
  commands with `MSYS_NO_PATHCONV=1`.
- Line endings are LF everywhere (`.gitattributes`); pipelines and Docker builds run on Linux.
