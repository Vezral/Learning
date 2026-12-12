---
paths:
  - "tests/**"
---

# Tests (`tests/`)

xUnit v3 on Microsoft.Testing.Platform (`global.json`): run with `dotnet test` (`--project tests/<Project>` for
one). `tests/Directory.Build.props` imports the root one, so tests have the same code style and warnings as errors.
`api-build-push` runs every test before building images.

- **One test project per kind and project**, mirroring the project's folders and namespaces:
  `tests/<Project>.Tests` (unit; no Docker, no database) and `tests/<Project>.IntegrationTests`.
- **A harness shared by several test projects goes in a support library `tests/Testing.<Area>`** (e.g.
  `Testing.SqlServer`), never copied: `tests/Directory.Build.props` makes `Testing.*` a plain library (not a test
  project) with `xunit.v3.extensibility.core` instead of `xunit.v3`. Projects using one add a global `<Using>`.
- **Tests never sit beside helpers; nothing at a project's root but the csproj** (and `xunit.runner.json`, which xUnit
  reads from the output folder). Tests of one feature or class go in the folder mirroring `src/` (`Features/Tasks/`);
  tests across every endpoint at the root of `Features/` (`GetEndpointsTests`), since every endpoint lives in a
  feature folder; the harness (fixtures, factories, snapshot helpers) in `Fixtures/`, a name `src/` doesn't use,
  imported everywhere by a global `<Using>`.
  Non-fixture helpers, once there are several, go in `Support/`.
- **Integration tests use a real SQL Server**, never EF's InMemory provider (it can't catch drift between the EF model
  and `Migrations/Schema`). One container per test run (`SqlServerFixture` in `Testing.SqlServer`, the only place
  with the `compose.yaml` image; each project registers it as an assembly fixture in `Fixtures/AssemblyFixtures.cs`);
  **each test class gets its own database**: `CreateMigratedDatabase()` (production schema, `SchemaMigrator`), or
  `CreateEmptyDatabase()` for tests of the migrations themselves. In Api tests, take `ApiFactory` as a class fixture
  (`IClassFixture<ApiFactory>`); for an endpoint that sends to Service Bus, `ServiceBusApiFactory` instead: `ApiFactory`
  plus its own emulator (compose.yaml's image, keep both on the same pin; the queues from
  `compose/servicebus-emulator.json`), whose `ServiceBusConnectionString` lets the test receive what was sent. For an
  empty database per test, implement `IAsyncLifetime` on the test class and call `factory.ResetDatabaseAsync()` in
  `InitializeAsync` (Respawn: deletes every row in foreign key order, keeping `DatabaseSchema.SystemTables`, i.e. the
  DbUp journal; a new system table goes in `DatabaseSchema.SystemTables`, in Migrations). Then a test can assert exact
  results.
- **Each test inserts the minimal rows it needs** (through the API, like `TaskEndpointsTests`), never the dev data:
  dev data changes with features and would make assertions depend on it. Only `GetEndpointsTests` uses it.
- **Assert only with Shouldly** (`value.ShouldBe(…)`, global `using Shouldly`), never xUnit's `Assert` (banned in
  `tests/BannedSymbols.txt`: `RS0030`).
- **One JSON snapshot per GET endpoint, in `GetEndpointsTests`**, so any change to a GET response, or to the dev
  data, is a conscious one. It runs against `SeededApiFactory`: a new database holding the local dev data
  (`src/Migrations/DevData`, loaded by `DevData.LoadAsync` as the Migrations app does; fixed Ids and dates, so no
  scrubbing). It also proves the export → load → API → JSON round trip loses nothing (precision, culture). A new
  dev-data export changes these snapshots: review and approve them in the same pull request. Endpoints are keyed
  `<endpoints class>.<WithName>` (`TaskEndpoints.GetTask`), so names only need to be unique per feature.
  **A new GET endpoint needs no test edit**: `GetEndpoints` (`Fixtures/GetEndpoint.cs`, `IXunitSerializable` rows)
  finds every GET endpoint at discovery, without a database; `TestUrl` builds its URL from values declared on the
  endpoint (`src/Api/Common`): `[TestRouteValue("id", "<dev data Id>")]` / `[TestQueryValue(…)]` on a handler
  method. Every route parameter needs exactly one value, and a route value must name a route parameter; otherwise
  the test fails naming it. Route values are dev-data keys: a dev-data export that changes them changes the
  attributes too. Each endpoint is its own test case before it runs (`preEnumerateTheories` in that project's
  `xunit.runner.json`; turn it off if discovery gets slow). `[TestIgnore("reason")]` skips an endpoint that can't be snapshotted (reported as skipped).
  `NoUnusedSnapshots` fails on an approved file whose endpoint no longer exists or is ignored: delete it.
  Approved files are committed in `Snapshots/` (`GetEndpointsTests.GetMatchesSnapshot.<Class>.<Name>.approved.json`).
  A failing snapshot writes `.received.json` (gitignored): review it, then approve by copying it over the
  `.approved.json` (no diff tool is launched). If a response ever gets a value that changes per run, scrub it in
  `JsonSnapshot.Format`.
- **Test names are PascalCase without underscores** (`CreateRejectsEmptyTitle`; the naming rules apply).
- **Pass `TestContext.Current.CancellationToken`** to every call that takes a token (xUnit analyzer `xUnit1051`).
- Read API responses into a test-side record (`TaskResponse`), not the entity: entities have private setters.
