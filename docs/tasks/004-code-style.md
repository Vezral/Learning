# 004: Code style: .editorconfig, enforced on build

- **Started:** 2026-11-06
- **Status:** done (2026-11-06)

## Goal

One code style for editors, `dotnet format` and the build, matching the existing code.

## Decisions

- **Custom C# rules, not the `dotnet new editorconfig` defaults.** The defaults were tried and reverted: almost
  everything is `silent`/`suggestion` (nothing enforced), and they add blank lines between `using` groups.
- **Rules are `warning` or `silent`, never `suggestion`.**
- **4-space indent for every file type except Terraform** (2, since `terraform fmt` isn't configurable).
- **Left out:** IDE2005/IDE2006 (IDE2006 would move `=>` to the next line), CA1305. **Added:** CA1859 as `warning`,
  CA1822 as `silent`, IDE0200 as `warning`.
- **Enforced on build** via `Directory.Build.props` (`EnforceCodeStyleInBuild`, `TreatWarningsAsErrors`,
  `GenerateDocumentationFile` for IDE0005, `NoWarn CS1591`), shared by every project. Any warning fails the build,
  including NuGet vulnerability warnings.
- **No default for `CancellationToken` parameters**: no analyzer covers it, so it's a rule in
  `.claude/rules/csharp.md`.
- **`.vscode/settings.json`** mirrors final newline / trailing whitespace / EOL, because VS Code's formatters (e.g. the
  built-in JSON one on format on save) read those settings, not `.editorconfig`.

## Steps

- [x] `.editorconfig` (general section + C# rules), `dotnet format --verify-no-changes` passes
- [x] Fix files without a final newline or with CRLF in the working copy
- [x] `Directory.Build.props`; Dockerfiles copy it before `dotnet restore`; `api-build-push` triggers on it and on
  `.editorconfig`
- [x] `.vscode/settings.json`, EditorConfig extension recommended
- [x] Remove the `CancellationToken` default from `IAppDbContext.SaveChangesAsync`

## Verification

`dotnet build Learning.slnx -c Release` succeeds; a temporary unused `using` failed it with `error IDE0005`. Both
Docker images build.
