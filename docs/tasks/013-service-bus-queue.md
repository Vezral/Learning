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
- **Message contract `HeartbeatRequested(DateTimeOffset RequestedAt)`**, declared in both projects: a shared library
  for one record isn't worth it.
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
  - [ ] Push; `terraform-infra` dev then prod: only additions and the env var/app setting changes, nothing destroyed;
    `disableLocalAuth: true`.
- [ ] Commit 2, local setup, C# (hands-on), tests, docs.
  - [ ] Packages, csproj references, Compose emulator + config, local settings, `Api.http`.
  - [ ] Step 1 (hands-on): `HeartbeatWriter` shared by the functions, registered in `Program.cs`; tests updated.
  - [ ] Step 2 (hands-on): `WriteQueuedHeartbeat` (Service Bus trigger); `WriteQueuedHeartbeatTests`.
  - [ ] Step 3 (hands-on): the API's `ServiceBusClient` and sender in `Program.cs`.
  - [ ] Step 4 (hands-on): `POST /heartbeats` (`Features/Heartbeats`), 202 with the message id;
    `HeartbeatEndpointsTests` against the emulator.
  - [ ] Step 5: end to end locally; the queue holds messages while the function is stopped; redelivery while SQL is
    down.
  - [ ] Push; `api-build-push` → `api-deploy`, `heartbeat-build-deploy`, dev then prod.
  - [ ] In Azure: `POST /heartbeats` → 202, `WriteQueuedHeartbeat` and `Wrote heartbeat <id>` in Application Insights,
    queue counts 0 active, 0 dead-lettered; the next timer run still succeeds.

## Verification

## Notes
