# CLAUDE.md

## Goal

This repo is for practising **full infra-as-code wiring as for a production-ready, multi-region web app**. Prefer the
production-grade approach over the quick one:

- Resources, role assignments, Azure DevOps environments, approvals and pipelines are defined in Terraform.
- **Identities, groups and secrets are split by privilege:**
  - **Highest-level → click-ops.** The admin group, the Terraform pipeline identity (`sc-learning-terraform`) and their
    Azure DevOps memberships (org access, Basic licence, Project Administrators). These sit at the
    bootstrap level; Terraform only *references* them (object IDs in tfvars, lookups by name) and assigns Azure roles
    to them. Every such manual step is documented in `infra/README.md`.
  - **Restricted → Terraform.** Narrowly scoped identities, groups and secrets that the Terraform identity is allowed
    to grant (e.g. the ACR push identity with `AcrPush`) are created by the `infra` stack. The Terraform identity can
    only assign the roles allowed by its RBAC condition (`infra/bootstrap/terraform-identity.tf`), so it can never
    create something more privileged than itself.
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
- **Shared** resource groups: `rg-learning-tfstate` (state store) and `rg-learning` (the shared ACR).
- **test** and **prod**, each with Container Apps in **eastus2 and southeastasia**, in their own resource groups
  (e.g. `rg-learning-test-eastus2`, `rg-learning-prod-southeastasia`), created by bootstrap.
- One shared ACR (`rg-learning`, eastus2) for all environments: build once, deploy the same immutable `<BuildId>` tag
  to test, then to prod after approval. No geo-replication, no global front door.
- Per-environment Terraform identity (click-ops, bootstrap level) whose roles are scoped to that environment's
  resource groups only — the prod identity cannot touch test and vice versa. Per-environment
  `terraform-infra-<env>` and `app-<env>-<region>` Azure DevOps environments for gates and deployment history.
- In a real organisation each environment would usually get its own subscription; the design keeps that move easy
  (swap resource-group scopes for subscription scopes).

## Layout

- `Api/` — ASP.NET Core (.NET 10) API; `Api/Dockerfile` builds with the repo root as context.
- `infra/bootstrap/` — state store, Azure roles for the (click-ops) Terraform identity, `terraform-infra`
  pipeline/environment/approval. Applied locally only.
- `infra/` — shared Basic ACR (eastus2), push identity, app service connection and pipeline.
- `pipelines/app.yml` — builds and pushes the API image (`api:<BuildId>` + `latest`) to the shared ACR when image
  inputs change on `main` (`Api/`, `.dockerignore`, `Learning.slnx`, `app.yml`); include-list trigger.
- `pipelines/terraform-infra.yml` — Plan → approval → Apply for `infra` (via `pipelines/templates/`).

See `infra/README.md` for the runbook.

## Status

- **Done and verified:** bootstrap applied (state migrated to remote), `terraform-infra` pipeline applies `infra`,
  shared Basic ACR in eastus2, `api-build-push` builds and pushes the image.
- **Next:** the test/prod phase above — per-environment resource groups and Terraform identities (bootstrap +
  click-ops), Azure Container Apps per environment and region, `terraform-infra` and app pipeline stages per
  environment with approvals for prod.

## Gotchas

- **Resource providers are registered explicitly** (`resource_provider_registrations = "none"` +
  `resource_providers_to_register` in each stack's `providers.tf`). New resource types need their provider added,
  e.g. `Microsoft.App` and `Microsoft.OperationalInsights` for Container Apps.
- **The Terraform identity's role allow-list** (`assignable_role_ids` in `infra/bootstrap/terraform-identity.tf`)
  limits which roles `infra` can grant. New roles (e.g. `AcrPull`) must be added there first — a bootstrap change,
  applied locally.
- **Service connection names are hardcoded in pipeline YAML** (`sc-learning-acr` in `app.yml`, `sc-learning-terraform`
  in `templates/terraform-step.yml`) because `azureSubscription` is resolved at compile time. Keep them in sync with
  Terraform / the click-ops names.
- **Git Bash on Windows** rewrites arguments starting with `/` (e.g. `az … --scope /subscriptions/…`). Prefix such
  commands with `MSYS_NO_PATHCONV=1`.
- Line endings are LF everywhere (`.gitattributes`); pipelines and Docker builds run on Linux.
