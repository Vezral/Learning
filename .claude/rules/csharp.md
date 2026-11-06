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
  caller passes one, so a forgotten token is a compile error rather than a request that can't be cancelled. No
  analyzer covers this (CA2016 only flags a token that isn't passed on), so check it by hand. Interfaces over
  framework methods (e.g. `IAppDbContext.SaveChangesAsync`) drop the default too; the framework method still
  implements them.
