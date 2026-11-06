---
paths:
  - "Api/**"
---

# API (`Api/`)

ASP.NET Core (.NET 10) minimal API. `Dockerfile` builds with the repo root as context.

## Structure

- `Features/<Feature>/` — endpoints, entities and their `IEntityTypeConfiguration` (e.g. `Features/Tasks/`, CRUD at
  `/tasks`). The namespace matches the folder (`Api.Features.Tasks`, enforced).
- `Infrastructure/` — EF Core for data access only: `AppDbContext` picks up every configuration with
  `ApplyConfigurationsFromAssembly`. **No EF migrations**: the schema comes from `Migrations/Schema`, so the model must
  match it.
- `Common/` — shared helpers, e.g. `SqlServerGuid` (IDs in SQL Server's `UNIQUEIDENTIFIER` sort order).
- DI: a Scrutor scan in `Program.cs` registers every class under its matching interface (`Foo` as `IFoo`, scoped).
  Endpoints take `IAppDbContext`, not `AppDbContext`.
- Connection string `ConnectionStrings:Database`: the `sa` login locally (Compose environment variable, or user
  secrets for `dotnet run`), the app's managed identity in Azure (set by Terraform).
