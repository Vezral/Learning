---
paths:
  - "src/Functions/**"
  - "tests/Heartbeat.IntegrationTests/**"
---

# Azure Functions (`src/Functions/`)

One folder per function app (`src/Functions/<App>/`), each a .NET isolated worker on Flex Consumption (FC1, Linux),
with its Azure resources in `infra/modules/environment/<app>.tf` and its own `<app>-build-deploy` pipeline. Today:
`Heartbeat` (`WriteHeartbeat`, a timer that inserts a row into `dbo.Heartbeat` with Dapper).

- **A function is a class with a `[Function]` method**; the worker SDK's source generator finds it (no registration in
  `Program.cs`) and writes `functions.metadata`. Several functions may share an app; Flex Consumption scales them
  by trigger group (all HTTP functions together, most other triggers each on their own), and a timer stays a
  single run through its lock.
- **Settings are app settings**, flat with `__` (`ConnectionStrings__Database`); a trigger reads one with `%Name%`
  (`%HeartbeatSchedule%`). Locally from `local.settings.json` (committed, no secrets) and user secrets; in Azure from
  `local.heartbeat_app_settings` in `heartbeat.tf` (the complete list: azapi, see `terraform.md`).
- **Timer schedules are UTC in Azure**: Linux plans ignore `WEBSITE_TIME_ZONE`, and Core Tools uses the machine's
  local time zone. Each run leaves a lock and a schedule record in host storage (Azurite locally); a missed run fires
  once at start-up with `IsPastDue`.
- **No keys anywhere**: host storage (`AzureWebJobsStorage__accountName/__credential/__clientId`), the deployment
  container, SQL and Application Insights all use the app's user-assigned identity. The Azure Monitor exporter only
  runs when `APPLICATIONINSIGHTS_CONNECTION_STRING` is set and signs in with `AZURE_CLIENT_ID`'s identity.
- **Run a non-HTTP function by hand with `curl`**, not the portal: `POST /admin/functions/<Name>` with the master key
  (`infra/README.md`). The portal's *Test/Run* adds a live-logs header that OpenTelemetry mode doesn't support: `202`,
  then nothing. **Rotate the master key** with `POST /admin/host/keys/_master` (current key in `x-functions-key`);
  `az functionapp keys set` returns `Not Found` on Flex.
- **Microsoft.Data.SqlClient stays on 6.1.x** (`Directory.Packages.props`): 7.0+ moves Entra ID authentication into a
  separate package.
- **Tests call the function class directly** (`new WriteHeartbeat(configuration, logger).Run(...)`), with a migrated
  database from `Testing.SqlServer`; the host and its triggers aren't involved.
- **Run locally** with `just heartbeat-start` (Core Tools, stack running) or *Attach to .NET Functions* (F5, connection
  string from user secrets; README.md). Core Tools reads the project's user secrets itself, even from `bin/`.
