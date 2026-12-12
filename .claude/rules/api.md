---
paths:
  - "src/Api/**"
---

# API (`src/Api/`)

ASP.NET Core (.NET 10) minimal API. `Dockerfile` builds with the repo root as context.

## Structure

- `Features/<Feature>/` — endpoints, entities and their configuration (e.g. `Features/Tasks/`, CRUD at `/tasks`).
  The namespace matches the folder (`Api.Features.Tasks`, enforced). A new feature edits no shared file:
  - Endpoints: a class implementing `IEndpoints` (`Common/`); `app.MapEndpoints()` maps every one. Link to other
    endpoints by route name (`TypedResults.CreatedAtRoute(…, "GetTask", …)`), not a hand-built path.
    **Every handler is a method of that class, never a lambda** (`tasks.MapGet("/{id:guid}", Get)`): it can take
    attributes, such as the test values below.
  - Entities implement `IEntity` (`Guid Id`), plus `IAuditable` for `CreatedDate`/`UpdatedDate`. **EF Core sets
    all three; endpoints never do** (private setters): value generators on add (`SqlServerGuidValueGenerator`,
    `AuditDateValueGenerator`, one timestamp for both dates), and `UpdatedDateInterceptor` on entities in the
    `Modified` state. The generated values are set by `Add()`, so `Id` can be used before `SaveChangesAsync`. A
    change to only a child or owned entity doesn't bump the parent's `UpdatedDate`.
  - Configurations derive from `EntityTypeConfiguration<TEntity>` (`Infrastructure/`), which configures what all
    entities share (the generators above) before `ConfigureEntity`.
- `Infrastructure/` — EF Core for data access only. `AppDbContext` adds every `IEntity` to the model and every
  configuration with `ApplyConfigurationsFromAssembly`. Endpoints use `db.Set<TEntity>()`; no `DbSet` property per
  entity. **No EF migrations**: the schema comes from `Migrations/Schema`, so the model must match it.
- HTTP only behind the Container Apps ingress: no HTTPS redirection; forwarded headers (`X-Forwarded-Proto`) make
  generated URLs `https`.
- `Common/` — shared helpers, e.g. `SqlServerGuid` (IDs in SQL Server's `UNIQUEIDENTIFIER` sort order).
- **A GET endpoint with route or query parameters declares its test values**: `[TestRouteValue]` /
  `[TestQueryValue]` on the handler method; `[TestIgnore("reason")]` for one that can't be snapshotted. Metadata
  only, used by `GetEndpointsTests` (`.claude/rules/tests.md`).
- DI: a Scrutor scan in `Program.cs` registers every class under its matching interface (`Foo` as `IFoo`, scoped).
  Endpoints take `IAppDbContext`, not `AppDbContext`.
- Connection string `ConnectionStrings:Database`: the `sa` login locally (Compose environment variable, or user
  secrets for `dotnet run`), the app's managed identity in Azure (set by Terraform).
- **Service Bus**: one `ServiceBusClient` from the `ServiceBus` section (`AddAzureClients` → `AddServiceBusClient(
  GetSection(…))`, never a `ConnectionStrings` entry: Azure has no keys): the emulator's `connectionString` locally
  (`appsettings.Development.json`, Compose), `fullyQualifiedNamespace` + `credential` + `clientId` in Azure (set by
  Terraform). A singleton `ServiceBusSender` per queue, taken by endpoints as a parameter; nothing connects before the
  first send. `POST /heartbeats` (`Features/Heartbeats`) sends `HeartbeatRequest` as JSON with `BinaryData`'s
  default options (PascalCase, as the function reads it), `ContentType` and its own `MessageId`, and returns `202`.
