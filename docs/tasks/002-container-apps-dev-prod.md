# 002: dev and prod on Azure Container Apps

- **Started:** 2026-10-30
- **Status:** done (2026-10-30)

## Goal

Run the API in a dev and a prod environment, deployed by a pipeline: dev first, prod after approval, the same image
tag in both.

## Decisions

- **Multi-region by design, eastus2 only for now.** Regional resources loop over a list of regions; southeastasia
  was dropped after `MaxNumberOfGlobalEnvironmentsInSubExceeded`.
- **Resource group names say global or regional**: `rg-learning-<env>` (identities) vs `rg-learning-<env>-<region>`.
- **One Container Apps environment per region, shared by dev and prod** (`cae-learning-eus2` in
  `rg-learning-eastus2`, shared stack): the free trial allows one per region
  (`MaxNumberOfRegionalEnvironmentsInSubExceeded`).
- **One deploy identity per environment** (`sc-learning-deploy-<env>`, Container Apps Contributor on that
  environment's resource groups and on the shared environment for its join check).
- **The app image is owned by `api-deploy`** after the first revision (`ignore_changes`).

## Steps

- [x] `infra/modules/environment` and `modules/app-region`; `infra/environments/dev` and `prod`
- [x] `terraform-infra`: shared → dev → prod, each with its own approval environment
- [x] `api-deploy`: triggered by `api-build-push`, dev then prod after approval on `app-prod-eastus2`
- [x] Fix: Apply stages skipped after a skipped `Apply_shared` (`succeeded()` checks the whole upstream graph)

## Verification

`terraform-infra` created `rg-learning-eastus2` (`cae-learning-eus2`, `log-learning-eus2`) and per environment
`rg-learning-<env>`, `rg-learning-<env>-eastus2` with `ca-learning-api-<env>-eus2` and `sc-learning-deploy-<env>`.
`api-deploy` deployed a tag to dev and then prod; both endpoints answered.

## Notes

- Dev's own Container Apps environment (from before the shared one) was deleted by hand and removed from state
  (`terraform state rm`).
