# 013: Service Bus queue for heartbeats

- **Started:** 2026-12-12
- **Status:** in progress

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
  Receiver* for the heartbeat identity (neither on bootstrap's deny-list). Check that Flex Consumption scales from
  zero on a message with Receiver only; if not, Data Owner, and record why.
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

- [ ] Commit 1, infra: `service-bus.tf` (namespace, queue, roles), heartbeat app settings, API env vars
  (`app-region`), outputs, docs.
  - [x] `terraform validate` for dev and prod; both namespace names available (`CheckNameAvailability`).
  - [ ] Pushed with commit 2 (both at the end); `terraform-infra` dev then prod: only additions and the env var/app
    setting changes, nothing destroyed; `disableLocalAuth: true`. Apply before the code deploys finish, or re-run
    them after (the 012 lesson: `api-deploy` migrated before the apply).
- [ ] Commit 2, local setup, C# (hands-on), tests, docs. Each step brings the setup it needs (prepared and checked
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
  - [ ] Push; `api-build-push` → `api-deploy`, `heartbeat-build-deploy`, dev then prod.
  - [ ] In Azure: `POST /heartbeats` → 202, `WriteQueuedHeartbeat` and `Wrote heartbeat <id>` in Application Insights,
    queue counts 0 active, 0 dead-lettered; the next timer run still succeeds.

## Verification

## Notes

- **Azure.Messaging.ServiceBus 7.20.x and Microsoft.Extensions.Azure 1.13.x, not the latest**: 7.21 and 1.14 need
  Azure.Core 1.61+, which has its own `ManagedIdentityCredential`; with Azure.Identity 1.17 (pinned for
  Microsoft.Data.SqlClient 6.1) that is `CS0433` (the type exists in both). Transitive pinning also applied 7.21 to
  the Functions extension. Move together with the SqlClient 7 upgrade.
- **Emulator 2.0.1**: the Learn page's Compose example (mssql/server backing it, `SQL_SERVER`, `MSSQL_SA_PASSWORD`,
  `ACCEPT_EULA`) works with the stack's `sql` service (it adds `SbGatewayDatabase` and
  `SbMessageContainerDatabase00001` there); `/health` on port 5300.
