# CLAUDE.md

## Goal

This repo is for practising **full infra-as-code wiring as for a production-ready, multi-region web app**. Prefer the
production-grade approach over the quick one:

- Resources, role assignments, Azure DevOps environments, approvals and pipelines are defined in Terraform.
- **Identities, groups and secrets are split by privilege:**
  - **Highest-level → click-ops.** The admin group, the Terraform pipeline identity (`sc-learning-terraform`) and their
    Azure DevOps memberships (org access, licences, Project / Project Collection Administrators). These sit at the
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

- `eastus2` — primary region for **all global/shared resources** (state store, identities, resource groups, the
  single shared Basic ACR).
- `southeastasia` — secondary region. No resources yet; workloads there will pull images cross-region from eastus2.

## Target environments (not built yet — next phase, with Azure Container Apps)

- **test** and **prod**, each in its **own subscription**, each with Container Apps in **eastus2 and southeastasia**.
- The current subscription is the **shared (platform) subscription**: state store, bootstrap, Terraform/pipeline
  identities' Azure roles and the shared ACR. Test and prod subscriptions hold only their own workloads.
- One shared ACR (shared subscription, eastus2) for all environments: build once, deploy the same immutable
  `<BuildId>` tag to test, then to prod after approval. No geo-replication, no global front door.
- Per-environment Terraform identity scoped to its subscription (click-ops, bootstrap level); per-environment
  `terraform-infra-<env>` and `app-<env>-<region>` Azure DevOps environments for gates and deployment history.

## Layout

- `Api/` — ASP.NET Core (.NET 10) API; `Api/Dockerfile` builds with the repo root as context.
- `infra/bootstrap/` — state store, Azure roles for the (click-ops) Terraform identity, `terraform-infra`
  pipeline/environment/approval. Applied locally only.
- `infra/` — shared Basic ACR (eastus2), push identity, app service connection and pipeline.
- `pipelines/app.yml` — builds and pushes the API image to ACR on every update to `main`.
- `pipelines/terraform-infra.yml` — Plan → approval → Apply for `infra` (via `pipelines/templates/`).

See `infra/README.md` for the runbook.
