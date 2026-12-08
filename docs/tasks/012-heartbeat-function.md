# 012: Heartbeat Azure Function

- **Started:** 2026-12-08
- **Status:** in progress

## Goal

Learn to set up an Azure Function the repo's way (Terraform, pipelines, managed identities, no secrets): a
timer-triggered function per environment that writes one row to a new `dbo.Heartbeat` table every day at 09:00
UTC+08:00 (01:00 UTC).

## Decisions

- **A database write, not an HTTP ping of the API.** A request every minute keeps a Container App from scaling to zero
  (5-minute cooldown): about 650k vCPU-seconds a month per app against a 180k free grant (~$16/month per app).
- **Daily, not hourly.** The free-offer database pauses after 60 idle minutes; an hourly write keeps it online all
  month (~1.3M vCore-seconds against the 100k free limit), so it would run out in 2–3 days and pause until next month.
  Each daily write wakes it for about an hour: ~54k vCore-seconds a month.
- **Flex Consumption (FC1, Linux)**, Azure's current serverless plan; Linux Consumption is legacy.
- **Identity-based host storage via resource-group vending.** Flex Consumption needs host storage (timer lock and
  schedule record) and a deployment container; without keys the function's identity needs Storage Blob Data Owner,
  which is on the Terraform identity's deny-list (delegation conditions can check the role and principal, not the
  scope). Bootstrap, acting as the platform layer, now owns `rg-learning-<env>-<region>` and gives the Terraform
  identity a second RBAC Administrator assignment there allowing only Storage Blob Data Owner; the state store's
  group is outside every such scope. This is the one-subscription form of subscription vending, where the state and
  the platform live in a subscription the workload identity can't reach.
- Rejected: a storage account key (a full-control, long-lived secret in state and app settings; security baselines
  flag shared-key access); the admin granting the role by hand (not reproducible, invisible in plans).
- **Four commits**: resource-group vending; generic database-user permissions (`Identities:<Key>`); a shared SQL
  Server test fixture; then the heartbeat itself. The function project and local setup are created by hand in VS
  Code as a hands-on exercise.

## Steps

- [ ] Commit 1, resource-group vending: `bootstrap/environments.tf` (vended groups, one-time imports, scoped
  delegation), the environment module looks the groups up, `environments/<env>/removed.tf`; docs.
  - [x] Bootstrap applied locally (imports + delegations), then the `import` block removed.
  - [ ] `terraform-infra`: dev and prod plans show the groups removed from state, nothing destroyed.
- [x] Commit 2, generic permissions: `Permissions/NNNN_<Key>User.sql` with `Identities:<Key>:Name/ClientId`
  (`DatabaseUsers`). Checked locally: without settings it skips `0001_AppUser.sql`; with a fake `App` identity it
  runs that script with the values substituted (box SQL Server then rejects `TYPE = E`, as expected).
- [x] Commit 3, shared SQL Server test fixture (`tests/Testing.SqlServer`); all 29 tests pass locally.
- [ ] Push commits 1–3 together:
  - [ ] `terraform-infra`: dev and prod show the regional groups removed from state (no destroy) and the migration
    job's `AppIdentity__*` → `Identities__App__*`.
  - [ ] `api-build-push`: tests pass.
  - [ ] `api-deploy`: the migrate log runs `0001_AppUser.sql` for `App` (re-run if it ran before the dev apply and
    skipped it); `/tasks` smoke test passes.
- [ ] Commit 4, heartbeat: table and user, `src/Heartbeat` (hands-on), tests, `heartbeat.tf`, pipeline, local setup,
  docs.

## Verification

## Notes

- **The state store's protection is weaker than the deny-list suggests** (found while designing the vending): the
  Terraform identity is Contributor on the subscription, which allows `Microsoft.Storage/storageAccounts/write` and
  `listKeys`, so it could re-enable shared-key access on the state account and read `tfstate-bootstrap` with the key.
  It could also move the state account into a vended group (`moveResources` is in Contributor) and grant itself Storage
  Blob Data Owner there. Both need a compromised pipeline plus an approved apply. Fixes: an Azure Policy deny on
  `allowSharedKeyAccess` and on resource moves for `rg-learning-tfstate`, or the state in its own subscription.
  Copy to `backlog.md` when finishing.
