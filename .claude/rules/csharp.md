---
paths:
  - "**/*.cs"
  - "**/*.csproj"
  - "Directory.Build.props"
  - ".editorconfig"
---

# C# and .NET (every project)

## Code style

- Style lives in `.editorconfig`. Check with `dotnet format Learning.slnx --verify-no-changes`, fix with
  `dotnet format Learning.slnx`.
- The build enforces it (`EnforceCodeStyleInBuild`, `TreatWarningsAsErrors` in `Directory.Build.props`), so any
  style, compiler or NuGet warning fails `dotnet build` and the Docker images, including a newly published package
  vulnerability (`NU1901`–`NU1904`): update or pin the package, as for `System.Security.Cryptography.Pkcs`.
- **`.editorconfig` rules are never `suggestion`:** `warning` (enforced; `dotnet format` fixes or reports it) or
  `silent` (only offered as a refactoring). A suggestion is neither enforced nor quiet.
- Shared project properties go in `Directory.Build.props`; a csproj keeps only project-specific ones (SDK,
  `UserSecretsId`, package references). The Dockerfiles copy `Directory.Build.props` before `dotnet restore`.
- **Package versions live only in `Directory.Packages.props`** (Central Package Management): a csproj has
  `<PackageReference Include="…" />` without `Version`. A vulnerable transitive package is pinned there with a
  `PackageVersion` (transitive pinning is on), not with an extra `PackageReference`.

## Rules

- **Comments are terse: one line where possible.** Say why, not what the code already says. A two-line comment
  should be rare; a comment of three or more lines is a strong sign the code should be simplified (better names,
  a smaller method, a named type) rather than explained. This includes XML doc comments.
- **Design for 10+ implementations where applicable.** Before adding a member, registration or mapping per type
  (per entity, feature, endpoint group), ask how it looks with ten. Prefer one generic or convention-based mechanism
  that new types join without editing a shared file: e.g. `IAppDbContext.Set<T>()` restricted to `IEntity` instead
  of a `DbSet` property per entity, assembly scanning (Scrutor, `ApplyConfigurationsFromAssembly`) instead of
  listing types. Use a marker interface or base type to keep the generic scope narrow.
- **No default value for `CancellationToken` parameters** (`CancellationToken cancellationToken = default`): every
  caller passes one, so a forgotten token is a compile error rather than a request that can't be cancelled. Enforced
  by `APP0001` (`src/Analyzers`). Interfaces over framework methods (e.g. `IAppDbContext.SaveChangesAsync`) drop the
  default too; the framework method still implements them.

## The repo's own analyzers (`src/Analyzers`)

- **A rule that can be checked by code is an analyzer, not only a line here**: it fails the build like any warning.
  Ban an API with `BannedSymbols.txt` (`Microsoft.CodeAnalysis.BannedApiAnalyzers`, `RS0030`; `tests/` has one)
  before writing a custom analyzer.
- `Directory.Build.props` adds `src/Analyzers` to every project as an analyzer, except projects named `Analyzers*`.
  It targets `netstandard2.0` and references `Microsoft.CodeAnalysis.CSharp` 5.0.0: never newer than the oldest
  compiler that loads it (the first .NET 10 SDK).
- **A custom rule:** id `APP<NNNN>`, severity `Warning`, a folder per category (`Design/`), a row in
  `AnalyzerReleases.Unshipped.md` (release tracking, `RS2008`), and tests in `tests/Analyzers.Tests` with
  `CSharpAnalyzerTest` (`{|APP0001:…|}` marks the expected span).
- The Dockerfiles copy `src/Analyzers/Analyzers.csproj` before `dotnet restore`.
- **The IDE keeps the analyzer it loaded first:** after changing a rule, `dotnet build`, then *C#: Restart Language
  Server* (VS Code). The command-line build is always current.
