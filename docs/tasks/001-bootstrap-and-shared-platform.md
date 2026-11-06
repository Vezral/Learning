# 001: Bootstrap, shared ACR and the infra pipeline

- **Started:** 2026-10-27
- **Status:** done (2026-10-30)

## Goal

Remote Terraform state, a Terraform pipeline identity that can't escalate its own privileges, a shared container
registry, and images built and pushed by a pipeline.

## Decisions

- **One shared Basic ACR** in eastus2 for all environments instead of one per region (cheapest; no
  geo-replication). Build once, deploy the same immutable tag everywhere.
- **Azure DevOps by hand, once**: pipelines, environments and approvals were briefly removed from Terraform
  (2026-10-29). Restricted identities' service connections were re-added to Terraform (2026-10-30), because the
  connection's issuer/subject feed the federated credential in the same apply.
- **Pipeline values in committed variable templates** (`pipelines/vars/`), not variable groups: available at compile
  time and reviewed in PRs.
- **Bootstrap reduced to the state store and the Terraform identity's own permissions** (state access, RBAC
  Administrator with the `denied_roles` deny-list). Everything else moved to `infra`.
- **No management locks**: a `CanNotDelete` lock also blocked role-assignment changes on the state store;
  `prevent_destroy`, blob versioning and soft delete protect it instead.
- **Image tag `<YYYYMMDD>.<n>`**, the run's default build number.

## Steps

- [x] Bootstrap: storage account, `tfstate` and `tfstate-bootstrap` containers, Terraform identity roles
- [x] `infra`: `rg-learning`, ACR, build identity, federated credential, role assignments, `sc-learning-build`
- [x] `terraform-infra` pipeline (Plan → approval → Apply)
- [x] `api-build-push` pipeline (path trigger on image inputs only)
- [x] Rebuild from scratch following `infra/README.md` steps 1–4

## Verification

Rebuilt from scratch on 2026-10-30 by following `infra/README.md`. Bootstrap applied locally; state in
`stlearningtfstate4v5k48`. The Terraform identity has RBAC Administrator with the deny-list condition and blob access
to `tfstate` only. `terraform-infra` created `rg-learning`, `acrlearningh3o3kt`, the build identity and
`sc-learning-build` in one apply. `api-build-push` pushed `api:<YYYYMMDD>.<n>` + `latest` with OCI labels.

## Notes

- After a rebuild, the state account and ACR get new random suffixes and service connections new IDs: update
  `pipelines/vars/shared.yml`.
