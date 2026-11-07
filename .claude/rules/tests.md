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
- **Tests never sit beside helpers; nothing at a project's root but the csproj.** Tests of one feature or class go
  in the folder mirroring `src/` (`Features/Tasks/`); tests across every endpoint at the root of `Features/`
  (`GetEndpointsTests`), since every endpoint lives in a feature folder; the harness (fixtures, factories, seed,
  snapshot helpers) in `Fixtures/`, a name `src/` doesn't use, imported everywhere by a global `<Using>`.
  Non-fixture helpers, once there are several, go in `Support/`.
- **Integration tests use a real SQL Server**, never EF's InMemory provider (it can't catch drift between the EF model
  and `Migrations/Schema`). One container per test run (`SqlServerFixture`, an assembly fixture; the `compose.yaml`
  image); **each test class gets its own database** with the production schema (`SchemaMigrator`): take
  `ApiFactory` as a class fixture (`IClassFixture<ApiFactory>`). For an empty database per test, implement
  `IAsyncLifetime` on the test class and call `factory.ResetDatabaseAsync()` in `InitializeAsync` (Respawn: deletes
  every row in foreign key order, keeping the tables in `ApiFactory._tablesToKeep`, i.e. the DbUp journal; a new
  system table goes there). Then a test can assert exact results; it also removes the migrations' seed row
  (`0002_InsertFirstTask`).
- **Assert only with Shouldly** (`value.ShouldBe(…)`, global `using Shouldly`), never xUnit's `Assert` (banned in
  `tests/BannedSymbols.txt`: `RS0030`).
- **One JSON snapshot per GET endpoint, in `GetEndpointsTests`**, so any change to a GET response is a conscious one.
  It runs against `SeededApiFactory`: a database reset with Respawn, then holding only the fixed rows of `Seed.sql`
  (fixed Ids and dates, so no scrubbing). Endpoints are keyed `<endpoints class>.<WithName>`
  (`TaskEndpoints.GetTask`), so names only need to be unique per feature. A new GET endpoint needs a name, a URL in
  `GetEndpointsTests._urls` and, if it needs data, rows in `Seed.sql`; `EveryGetEndpointHasAUrl` fails until it has
  one. Approved files are committed in `Snapshots/`
  (`GetEndpointsTests.GetMatchesSnapshot.<Class>.<Name>.approved.json`). A failing snapshot writes `.received.json`
  (gitignored): review it, then approve by copying it over the `.approved.json` (no diff tool is launched). If a
  response ever gets a value that changes per run, scrub it in `JsonSnapshot.Format`.
- **Test names are PascalCase without underscores** (`CreateRejectsEmptyTitle`; the naming rules apply).
- **Pass `TestContext.Current.CancellationToken`** to every call that takes a token (xUnit analyzer `xUnit1051`).
- Read API responses into a test-side record (`TaskResponse`), not the entity: entities have private setters.
