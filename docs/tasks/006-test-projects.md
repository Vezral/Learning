# 006: Test projects for the API

- **Started:** 2026-11-06
- **Status:** done (2026-11-06)

## Goal

Unit and integration tests for the API, in a layout that scales to several APIs, run by `api-build-push` before
images are built.

## Decisions

- **`src/` + `tests/`** at the repo root; projects keep their names (`Api`, `Migrations`): future entities aren't all
  tasks.
- **One test project per kind and project:** `tests/Api.Tests` (unit) and `tests/Api.IntegrationTests`, mirroring
  `src/Api` folders and namespaces.
- **xUnit v3 on Microsoft.Testing.Platform** (`global.json`): the .NET 10 SDK's `dotnet test` no longer runs xUnit v3
  through VSTest, so no `Microsoft.NET.Test.Sdk` or `xunit.runner.visualstudio`.
- **Integration tests against a real SQL Server** (Testcontainers, the same image as Compose), with the schema from
  the DbUp scripts (`SchemaMigrator`, extracted from `Migrations/Program.cs`), not EF's InMemory provider: only a real
  database catches drift between the EF model and `Migrations/Schema`. One container per test run (`AssemblyFixture`).
- **Central Package Management** (`Directory.Packages.props`, committed separately first) with transitive pinning for
  the `System.Security.Cryptography.Pkcs` security pin.

## Steps

- [x] Move `Api/` and `Migrations/` to `src/`; update the solution, Dockerfiles, Compose, pipelines, VS Code, rules,
  READMEs
- [x] `Directory.Packages.props` (commit `22f3333`)
- [x] `tests/Directory.Build.props`
- [x] `tests/Api.Tests`: `SqlServerGuid` sort order and version, EF model (every `IEntity` mapped, generated values,
  values set by `Add()`)
- [x] `tests/Api.IntegrationTests`: every `/tasks` endpoint, validation, `Location`, dates on create and update
- [x] Run the tests in `api-build-push` (before the image build; TRX results published)
- [x] Docs: README (*Running the tests*), CLAUDE.md, `.claude/rules/tests.md`, `pipelines.md`
- [x] Shouldly for every assertion
- [x] `GetEndpointsTests`: one approved snapshot per GET endpoint against fixed `Seed.sql` rows (no scrubbing), and a
  test that every registered GET endpoint has one
- [x] A database per test class (`SqlServerFixture` + `ApiFactory` class fixture), one container per run
- [x] Respawn: an empty database before each `TaskEndpointsTests` test and before the snapshot seed
- [x] Pin the SDK in `global.json` (10.0.403, `latestFeature`); `api-build-push` installs it (`useGlobalJson`)
- [x] Integration test layout: `Fixtures/` (harness), `Features/` (mirrors `src/Api`; endpoint-wide tests at its root)
- [x] Tests appear and run in VS Code's Test Explorer (checked by hand)
- [x] Commit (`4847e79`), and see the first `api-build-push` run pass in Azure DevOps

## Verification

Locally: `dotnet build -c Release` and `dotnet format --verify-no-changes` pass; `dotnet test` runs 18 tests (7 unit,
11 integration), all passing, twice in a row; a property removed from an approved snapshot fails it; a GET endpoint
without a URL fails `EveryGetEndpointHasAUrl`; the Compose stack builds from `src/` and answers `/tasks`.

In Azure DevOps (checked by hand): `api-build-push` ran the tests on the Microsoft-hosted agent (SQL Server via
Testcontainers), all passing, then built and pushed the images; `api-deploy` deployed them.

## Notes

- `git mv Api src/Api` failed with *Permission denied*: VS Code's C# Dev Kit holds the project folders open. Moving
  their contents works; the empty old folder goes once VS Code releases it.
- Testcontainers 4.16 deprecates `new MsSqlBuilder()`: pass the image to the constructor.
- `WebApplicationFactory<Program>` needs no `public partial class Program` on .NET 10.
- Shouldly's diff tool (DiffEngine) opened Vim from Git Bash and created empty approved files: `NoDiff()`.
- `System.Text.Json` escapes `<` and writes CRLF on Windows: relaxed encoder and `NewLine = "\n"` for snapshots.
- Snapshotting migration-seeded data needed scrubbing (`0002_InsertFirstTask` stores `SYSUTCDATETIME()`): first done
  with placeholders, then replaced by a test-only `Seed.sql` with fixed values.
- Verify (`Verify.XunitV3` 33) was considered: richer scrubbing, but its build requires a sponsorship or a declared
  exemption (SponsorCheck).
