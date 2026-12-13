# 013: Service Bus queue for heartbeats

- **Started:** 2026-12-12
- **Status:** done (2026-12-13)

## Goal

Learn Azure Service Bus the repo's way (Terraform, managed identities, no keys, a local emulator, real dependencies in
tests): `POST /heartbeats` on the API sends a message to a `heartbeats` queue, and a second function in the heartbeat
function app receives it and inserts a `dbo.Heartbeat` row, as the timer function does. The C# is a hands-on
exercise, one step at a time in chat.

## Decisions

- **Basic tier, one namespace per environment**: queues only, ~$0.05 per million operations, no base charge.
  Standard (~$10/month: topics, duplicate detection) isn't needed.
- **The namespace sits with its consumer**: `sbns-learning-<env>-eus2` in `rg-learning-<env>-eastus2`
  (`local.heartbeat_location`); every region's API sends to it, as they share the one database. Queue `heartbeats`,
  10 deliveries before dead-lettering (default). Local (SAS) auth disabled: Entra ID only.
- **Data roles on the queue only**: *Azure Service Bus Data Sender* for the API identity, *Azure Service Bus Data
  Receiver* for the heartbeat identity (neither on bootstrap's deny-list). Receiver is enough for Flex Consumption to
  scale from zero on the queue (checked after 9 idle hours), so no Data Owner.
- **One `ServiceBus` setting shape for both apps**: in Azure `ServiceBus__fullyQualifiedNamespace`,
  `ServiceBus__credential=managedidentity`, `ServiceBus__clientId`; locally the emulator's connection string (its
  documented fixed key, not a secret). The Functions trigger (`Connection = "ServiceBus"`) and
  `Microsoft.Extensions.Azure`'s `AddServiceBusClient` both read it. The queue name is `HeartbeatQueue`.
- **Locally: the Service Bus emulator in `compose.yaml`**, backed by the stack's SQL Server, its queue in a committed
  config file (like Azurite for storage).
- **Message contract `HeartbeatRequest(DateTimeOffset RequestedAt)`** (named like `TaskRequest`), declared in both
  projects, beside the code that sends or receives it: a shared library for one record isn't worth it.
- **Service Bus redelivery, not `[FixedDelayRetry]`** (the isolated worker supports retry policies on timer, not
  Service Bus, triggers): an exception abandons the message; after 10 deliveries it is dead-lettered.
- **The same row as the timer** (`DEFAULT VALUES`), so no schema change; the logs tell the sources apart.
- **Tests**: the function class called directly with `ServiceBusModelFactory.ServiceBusReceivedMessage`; the API
  through a real emulator (Testcontainers.ServiceBus, the Compose image and queue config).
- **Two commits**: infra first (settings and roles exist before code that reads them), then local setup, the C# and
  tests.

## Steps

- [x] Commit 1, infra: `service-bus.tf` (namespace, queue, roles), heartbeat app settings, API env vars
  (`app-region`), outputs, docs.
  - [x] `terraform validate` for dev and prod; both namespace names available (`CheckNameAvailability`).
  - [x] Pushed with commit 2 (both at the end); `terraform-infra` dev then prod, plans reviewed and approved by hand;
    `disableLocalAuth: true`. Apply before the code deploys finish, or re-run
    them after (the 012 lesson: `api-deploy` migrated before the apply).
- [x] Commit 2, local setup, C# (hands-on), tests, docs. Each step brings the setup it needs (prepared and checked
  once, then taken out until its step):
  - [x] Step 1 (hands-on): `HeartbeatWriter` shared by the functions, registered in `Program.cs`; tests updated.
    Refactored afterwards: the functions take `IHeartbeatWriter` (registered as `HeartbeatWriter`).
  - [x] Step 2 (hands-on): `WriteQueuedHeartbeat` (Service Bus trigger); `WriteQueuedHeartbeatTests`. Setup: the
    Functions Service Bus extension; `ServiceBus` and `HeartbeatQueue` in `local.settings.json`; the emulator in
    Compose (`compose/servicebus-emulator.json`, `.dockerignore`), so `just heartbeat-start` can listen.
  - [x] Step 3 (hands-on): the API's `ServiceBusClient` and sender in `Program.cs`. Setup: Azure.Messaging.ServiceBus
    7.20.1, Microsoft.Extensions.Azure 1.13.1; `HeartbeatQueue` in `appsettings.json`, the emulator in
    `appsettings.Development.json` and the Compose `api` service.
  - [x] Step 4 (hands-on): `POST /heartbeats` (`Features/Heartbeats`), 202 with the message id;
    `HeartbeatEndpointsTests` against the emulator. Setup: Testcontainers.ServiceBus (and Testcontainers.MsSql to the
    same version), `Api.http`.
  - [x] Step 5: end to end locally. `POST /heartbeats` → 202, then `Wrote heartbeat … for message <same id>
    (delivery 1)`; with the function stopped the messages waited and were processed on start-up; with `Learning`
    offline (not SQL Server: the emulator stores its data there) 10 failed deliveries in seconds, then dead-lettered.
  - [x] Docs: README, `infra/README.md` (send through the API, queue counts), rules (api, functions, tests,
    terraform), CLAUDE.md, backlog (emulator pin, SqlClient 7 follow-up).
  - [x] Push; `api-build-push` → `api-deploy`, `heartbeat-build-deploy`, dev then prod.
  - [x] In Azure: `POST /heartbeats` → 202, `Wrote heartbeat <id> for message <id>` in Application Insights, queue
    counts 0 active, 0 dead-lettered; scale from zero; the next timer run still succeeds (Verification).

## Verification

- dev (2026-12-12): namespace Basic, `disableLocalAuth: true`, TLS 1.2; the API (`20261212.1`) has the four Service Bus
  env vars and the function app both functions and settings. `POST /heartbeats` → `202` in 2.6 s (message
  `21775a54-…`); 13 s later `ServiceBusProcessor.ProcessMessage` succeeded (882 ms) and logged `Wrote heartbeat
  ef8f66c8-… for message 21775a54-… (…, delivery 1)`; queue 0 active, 0 dead-lettered. The run is named after the
  SDK's span, not `WriteQueuedHeartbeat`: search for the log. The app may have been warm from the deploy.
- prod (2026-12-12): the same settings (own heartbeat identity), `POST /heartbeats` → `202` in 2.1 s (message
  `96ec1f84-…`); 11 s later processed (936 ms), `Wrote heartbeat 021294fc-… for message 96ec1f84-… (…, delivery 1)`;
  queue 0 active, 0 dead-lettered.
- Scale from zero and a paused database (2026-12-13, after ~9 idle hours): in both environments the function started
  within seconds of the message (Receiver role only); deliveries 1–3 failed with `Connection Timeout Expired` (15 s
  each, redelivered at once) while the database resumed, delivery 4 wrote the row (`Wrote heartbeat … (…, delivery
  4)`, ~1 minute after the request); queues 0 active, 0 dead-lettered. The API's own first response took 26 s (its
  Container App starting from zero).
- Timer through `IHeartbeatWriter` (2026-12-13 01:00 UTC): dev and prod each wrote one row on the third attempt, as
  before the refactor.

## Notes

- **Azure.Messaging.ServiceBus 7.20.x and Microsoft.Extensions.Azure 1.13.x, not the latest**: 7.21 and 1.14 need
  Azure.Core 1.61+, which has its own `ManagedIdentityCredential`; with Azure.Identity 1.17 (pinned for
  Microsoft.Data.SqlClient 6.1) that is `CS0433` (the type exists in both). Transitive pinning also applied 7.21 to
  the Functions extension. Move together with the SqlClient 7 upgrade.
- **Emulator 2.0.1**: the Learn page's Compose example (mssql/server backing it, `SQL_SERVER`, `MSSQL_SA_PASSWORD`,
  `ACCEPT_EULA`) works with the stack's `sql` service (it adds `SbGatewayDatabase` and
  `SbMessageContainerDatabase00001` there); `/health` on port 5300.
- **A paused database uses 4 of the 10 deliveries**: no delay between deliveries, so the budget covers ~2.5 minutes of
  15 s timeouts. Copied to `backlog.md` (the longer connect timeout, now for both functions).
