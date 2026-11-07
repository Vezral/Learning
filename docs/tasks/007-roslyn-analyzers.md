# 007: Roslyn analyzers for the repo's own rules

- **Started:** 2026-11-07
- **Status:** done (2026-11-07)

## Goal

Rules that lived only in `.claude/rules/` fail the build instead (`TreatWarningsAsErrors`).

## Decisions

- **`src/Analyzers`, `netstandard2.0`**, referenced by every project from `Directory.Build.props`
  (`OutputItemType="Analyzer"`, `ReferenceOutputAssembly="false"`), except projects named `Analyzers*`: the tests
  reference it as a library, and a second reference to the same project would conflict.
- **`Microsoft.CodeAnalysis.CSharp` 5.0.0**, not the SDK's 5.9: an analyzer can't reference a newer compiler than the
  one loading it, and 5.0.0 shipped with the first .NET 10 SDK. `Microsoft.CodeAnalysis.Analyzers` has no 5.0.0;
  5.3.0 is only analyzers, so it doesn't raise the floor.
- **No xUnit `Assert` → `BannedApiAnalyzers`** (`RS0030`, `tests/BannedSymbols.txt`), not a custom rule: standard,
  and one line per banned API.
- **No `CancellationToken` default → `APP0001`**, a syntax-node analyzer on parameters (covers methods, local
  functions, lambdas and primary constructors; `CancellationToken? = null` too). The `APP` prefix is the repo's.
- **Tests on `Microsoft.CodeAnalysis.CSharp.Analyzer.Testing`** (`CSharpAnalyzerTest<,DefaultVerifier>`; the
  xUnit-specific verifier packages are deprecated), on .NET 9 reference assemblies (downloaded from NuGet when tests
  run).
- **One folder per category** (`Design/`) in both projects, since test projects keep nothing at the root but the
  csproj.

## Steps

- [x] `src/Analyzers` with `APP0001` and release tracking (`AnalyzerReleases.*.md`).
- [x] `tests/Analyzers.Tests`.
- [x] `Directory.Build.props`, `Directory.Packages.props`, `tests/Directory.Build.props` + `BannedSymbols.txt`,
  `Learning.slnx`, both Dockerfiles (copy `Analyzers.csproj` before restore).
- [x] `.claude/rules/csharp.md`, `tests.md`, `CLAUDE.md`.

## Verification

- `dotnet build Learning.slnx -c Release`: no warnings; `dotnet format --verify-no-changes` clean.
- `dotnet test --solution Learning.slnx -c Release`: 27 passed (9 analyzer tests).
- A temporary `CancellationToken cancellationToken = default` in `src/Api` failed the build with `APP0001`; a
  temporary `Assert.True(true)` in `Api.Tests` failed it with `RS0030`. Both removed.
- `docker build` of `src/Api/Dockerfile` and `src/Migrations/Dockerfile` succeeded.

## Notes

- Restore errors on the way: `NU1603` (no `Microsoft.CodeAnalysis.Analyzers` 5.0.0) and `NU1701` (the testing
  library only asks for `Workspaces` >= 1.0.1, a .NET Framework package): `Microsoft.CodeAnalysis.CSharp.Workspaces`
  5.0.0 is pinned through transitive pinning.
- Not yet in the pipeline: the first `api-build-push` run will prove it there (the analyzer tests need nuget.org).
