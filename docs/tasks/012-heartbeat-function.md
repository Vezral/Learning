# 012: Heartbeat Azure Function

- **Started:** 2026-12-08
- **Status:** done (2026-12-12)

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
- **`src/Functions/<App>/`**, grouping function apps rather than one top-level folder each.
- **Dapper over EF Core or raw `SqlCommand`**: one `INSERT … OUTPUT … DEFAULT VALUES`; EF would add a model and a
  second mapping of the schema for one statement. The database sets both columns (`NEWSEQUENTIALID()`,
  `SYSDATETIMEOFFSET()`).
- **OpenTelemetry (`telemetryMode`) over the Application Insights SDK**, the current recommendation for the isolated
  worker; Application Insights with local auth disabled, so the worker's exporter signs in with the app's identity.
- **Microsoft.Data.SqlClient 6.1.7**, what EF Core uses: 7.0+ moves Entra ID auth into
  `Microsoft.Data.SqlClient.Extensions.Azure`, and transitive pinning would have upgraded the API and Migrations too.
- **The schedule is UTC (`0 0 1 * * *`)**: `WEBSITE_TIME_ZONE` isn't supported on Linux plans, and Core Tools ignores
  it (it uses the machine's time zone).
- **`[FixedDelayRetry(5, "00:00:20")]`** covers a paused database resuming; checked locally by stopping SQL Server
  mid-run (attempts 20 s apart, recovered once it was back).
- **Local runs**: Azurite in `compose.yaml` for host storage; the connection string from `.env` (`just
  heartbeat-start`) or user secrets (F5), which Core Tools reads itself.
- **The function app is an `azapi_resource`, not `azurerm_function_app_flex_consumption`**: azurerm always adds an
  `AzureWebJobsStorage` connection string (empty key with identity auth), which the host prefers over the identity
  settings. With azapi the app settings are exactly the declared list.
- **CORS for `https://portal.azure.com`** so the portal can call the admin endpoint; its *Test/Run* still doesn't
  work with OpenTelemetry mode, so manual runs use `curl`.
- **A generic `templates/function-deploy.yml`** (`config-zip`, then wait for the function list) on the existing
  `app-<env>-eastus2` environments: prod reuses its approval, and the deploy identity gets only Website Contributor
  on the app.

## Steps

- [x] Commit 1, resource-group vending: `bootstrap/environments.tf` (vended groups, one-time imports, scoped
  delegation), the environment module looks the groups up, `environments/<env>/removed.tf`; docs.
  - [x] Bootstrap applied locally (imports + delegations), then the `import` block removed.
  - [x] `terraform-infra`: dev and prod plans show the groups removed from state, nothing destroyed.
- [x] Commit 2, generic permissions: `Permissions/NNNN_<Key>User.sql` with `Identities:<Key>:Name/ClientId`
  (`DatabaseUsers`). Checked locally: without settings it skips `0001_AppUser.sql`; with a fake `App` identity it
  runs that script with the values substituted (box SQL Server then rejects `TYPE = E`, as expected).
- [x] Commit 3, shared SQL Server test fixture (`tests/Testing.SqlServer`); all 29 tests pass locally.
- [x] Push commits 1–3 together (all pipelines green):
  - [x] `terraform-infra`: dev and prod show the regional groups removed from state (no destroy) and the migration
    job's `AppIdentity__*` → `Identities__App__*`.
  - [x] `api-build-push`: tests pass.
  - [x] `api-deploy`: the migrate log runs `0001_AppUser.sql` for `App` (re-run if it ran before the dev apply and
    skipped it); `/tasks` smoke test passes.
- [ ] Commit 4, heartbeat: table and user, `src/Functions/Heartbeat` (hands-on), tests, `heartbeat.tf`, pipeline,
  local setup, docs.
  - [x] Function project, Azurite, `just heartbeat-start`, F5 attach; rows written locally every minute; retry checked.
  - [x] `tests/Heartbeat.IntegrationTests`; all 30 tests pass.
  - [x] `heartbeat.tf`, providers, migration job settings; `terraform validate` passes for dev and prod.
  - [x] `heartbeat-build-deploy` + `templates/function-deploy.yml`; `api-build-push` excludes the function.
  - [x] `Program.cs`: the Azure Monitor exporter signs in with `AZURE_CLIENT_ID` (hands-on).
  - [x] Push; `terraform-infra` dev then prod (providers registered; no storage 403: `storage_use_azuread` was
    enough).
  - [x] `api-build-push` → `api-deploy`: both ran `0002_CreateHeartbeatTable.sql` but skipped
    `0002_HeartbeatUser.sql` (they migrated before the applies); fixed by the re-run below.
  - [x] Register `heartbeat-build-deploy` (`infra/README.md` step 6); deploy dev, then prod.
    - [x] First dev deploy: the zip was accepted and `WriteHeartbeat` listed, but `config-zip` failed with "Failed
      to fetch host key". `azurerm_function_app_flex_consumption` had added `AzureWebJobsStorage` (a connection string
      with an empty key); the host prefers it over the identity settings, so it couldn't reach host storage (keys,
      timer lock). Moved the app to `azapi_resource` with the complete app settings, adopted in place
      (`import` + `removed` in `environments/<env>/removed.tf`).
    - [x] Push; `terraform-infra` dev then prod (no `AzureWebJobsStorage`, host keys load); `import`/`removed` blocks
      removed.
    - [x] Manual run (admin endpoint, master key): telemetry arrives; first attempt timed out on the paused database,
      the rest failed `Login failed`: `api-deploy` had migrated dev and prod before their applies, skipping
      `0002_HeartbeatUser.sql`.
    - [x] Re-run `api-deploy` (creates the heartbeat users), then run the function again.
      - [x] dev: `Wrote heartbeat 9b2def38-…` in Application Insights, 2 s after the trigger (database awake).
      - [x] prod: `Wrote heartbeat 22838760-…`, invocation succeeded in 1.4 s on the first attempt; the idle
        instance was drained 2 minutes later (scale to zero).
    - [x] Portal *Code + Test*: needs CORS for `https://portal.azure.com` (added to `siteConfig`); push and apply.
    - [x] Portal *Test/Run* with `_master` answers `202`, then no invocation or trace. Reproduced with `curl` only by
      adding the portal's `#azfunclivelogssessionid` header (live log streaming, which the portal doesn't support
      with `telemetryMode: OpenTelemetry`); without it the same call runs every time (other bodies, lowercase
      name, browser and portal headers, unsampled `traceparent` all fine). Whether the portal's run executed
      without telemetry is unconfirmed. Manual runs use `curl` with the master key (`infra/README.md`).
    - [x] Rotated the dev master key (pasted into a chat while debugging): `az functionapp keys set` and the ARM
      `host/default/masterKey` route return `Not Found` on Flex; the host's `POST /admin/host/keys/_master` worked
      (old key now `401`).
  - [x] Run once by hand (`curl`, not the portal; see above): `Wrote heartbeat <id>` in Application Insights in dev
    and prod (the id comes from the inserted row's `OUTPUT`).
  - [x] Scheduled runs 2026-12-09 to 12-12 (checked 2026-12-12 in `log-learning-eus2`, `AppRequests`/`AppTraces`):
    every day in dev and prod, the 01:00:00 UTC trigger fired, and exactly one `Wrote heartbeat <id>` followed. The
    paused database takes about a minute to resume, so usually two attempts fail (`Connection Timeout Expired`
    after ~15 s, the SqlClient default) and the third succeeds at 01:01:09 in ~1 s. On dev's first day, the second
    attempt succeeded. That leaves 3 of the 5 retries unused.
- [x] Clean plans for the azapi app: declare the `hidden-link: /app-insights-resource-id` tag the portal adds, and
  send the plan ID as `serverfarms` (Azure's casing; azapi compares body strings exactly).

## Verification

- Locally: rows written every minute against compose's SQL Server and Azurite; stopping SQL Server mid-run showed
  the retries 20 s apart, recovering once it was back. `Heartbeat.IntegrationTests` with the other suites: 30 pass.
- Deployed by `heartbeat-build-deploy` to dev, then prod after approval; a manual `curl` run with the master key
  logged `Wrote heartbeat <id>` in each environment's `appi-learning-heartbeat-<env>-eus2`.
- Unattended, 2026-12-09 to 12-12, in both environments: the 01:00:00 UTC trigger fired every day and wrote exactly
  one row (`Wrote heartbeat <id>` in `AppTraces`, the attempts in `AppRequests` of `log-learning-eus2`), usually on
  the third attempt at 01:01:09 after two 15 s connection timeouts while the database resumed.

## Notes

- **The state store's protection is weaker than the deny-list suggests** (found while designing the vending): the
  Terraform identity is Contributor on the subscription, which allows `Microsoft.Storage/storageAccounts/write` and
  `listKeys`, so it could re-enable shared-key access on the state account and read `tfstate-bootstrap` with the key.
  It could also move the state account into a vended group (`moveResources` is in Contributor) and grant itself Storage
  Blob Data Owner there. Both need a compromised pipeline plus an approved apply. Fixes: an Azure Policy deny on
  `allowSharedKeyAccess` and on resource moves for `rg-learning-tfstate`, or the state in its own subscription.
  Copied to `backlog.md`.
- **The daily run logs two failures before it succeeds** (connection timeouts while the paused database resumes).
  Copied to `backlog.md`.
