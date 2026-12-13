---
paths:
  - "src/Functions/**"
  - "tests/Heartbeat.IntegrationTests/**"
---

# Azure Functions (`src/Functions/`)

One folder per function app (`src/Functions/<App>/`), each a .NET isolated worker on Flex Consumption (FC1, Linux),
with its Azure resources in `infra/modules/environment/<app>.tf` and its own `<app>-build-deploy` pipeline. Today:
`Heartbeat`: `WriteHeartbeat`, a timer, and `WriteQueuedHeartbeat`, a Service Bus trigger on `heartbeats` (sent by
the API's `POST /heartbeats`); both insert a row into `dbo.Heartbeat` through `IHeartbeatWriter` (`HeartbeatWriter`:
Dapper, a singleton registered in `Program.cs`).

- **A function is a class with a `[Function]` method**; the worker SDK's source generator finds it (no registration in
  `Program.cs`) and writes `functions.metadata`. Several functions may share an app; Flex Consumption scales them
  by trigger group (all HTTP functions together, most other triggers each on their own), and a timer stays a
  single run through its lock.
- **Settings are app settings**, flat with `__` (`ConnectionStrings__Database`); a trigger reads one with `%Name%`
  (`%HeartbeatSchedule%`). Locally from `local.settings.json` (committed, no secrets) and user secrets; in Azure from
  `local.heartbeat_app_settings` in `heartbeat.tf` (the complete list: azapi, see `terraform.md`).
- **Service Bus triggers** connect through the `ServiceBus` setting prefix (`Connection = "ServiceBus"`): the
  emulator's connection string locally, `ServiceBus__fullyQualifiedNamespace/__credential/__clientId` in Azure. The
  host completes a message on success and abandons it on an exception; Service Bus redelivers it at once (no delay)
  until `max_delivery_count` (10), then dead-letters it. Retry policies (`[FixedDelayRetry]`) don't apply to Service
  Bus triggers in the isolated worker. Delivery is at least once: a duplicate writes one more row. A paused database
  costs about 4 deliveries (15 s connect timeouts). Application Insights names each run
  `ServiceBusProcessor.ProcessMessage`, not the function: search for the `Wrote heartbeat … for message …` log.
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
  separate package. Its Azure.Identity 1.17 holds Azure.Messaging.ServiceBus at 7.20.x and Microsoft.Extensions.Azure
  at 1.13.x: newer ones bring an Azure.Core with its own `ManagedIdentityCredential` (`CS0433`).
- **Tests call the function class directly** (`new WriteHeartbeat(new HeartbeatWriter(configuration), logger)
  .Run(...)`), with a migrated database from `Testing.SqlServer`; the host and its triggers aren't involved. A Service
  Bus message comes from `ServiceBusModelFactory.ServiceBusReceivedMessage`.
- **Run locally** with `just heartbeat-start` (Core Tools, stack running: Azurite and the Service Bus emulator) or
  *Attach to .NET Functions* (F5, connection string from user secrets; README.md). Core Tools reads the project's
  user secrets itself, even from `bin/`.
