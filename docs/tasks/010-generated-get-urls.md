# 010: Generate the GET endpoint URLs in `GetEndpointsTests`

- **Started:** 2026-11-07
- **Status:** done (2026-11-07)

## Goal

A new GET endpoint gets a JSON snapshot without editing `GetEndpointsTests` (it used to need a hand-written URL in
`_urls`, checked by `EveryGetEndpointHasAUrl`).

## Decisions

- **Discovery like another project's `ApiQueryTests`**: `ClassData` (`GetEndpoints`) yields one `IXunitSerializable`
  `GetEndpoint` (name + route) per GET endpoint, read from `EndpointDataSource` of an app built with a placeholder
  connection string (never opened). The rows carry no URL: the dev data only exists in the seeded database at run
  time, so the test resolves the endpoint by name and builds the URL then.
- **Route values by convention, no override dictionary**: the entity is the 200 response type (`TypedResults`
  metadata; element type for a list); take its first row by primary key (table and columns from the EF model) and fill
  each parameter from the property of the same name. Nested routes (`/users/{userId}/tasks/{id}`) need no extra rule:
  the child row carries the parent's key. Bound with ASP.NET's `TemplateBinderFactory` (constraints, invariant
  formatting, no global route-name uniqueness). Rejected: parsing the DevData SQL at discovery (fragile), mapping by
  the route group's name (doesn't cover nested routes), endpoint metadata in `src/` (test concerns in the API).
- **`NoUnusedSnapshots`** replaces `EveryGetEndpointHasAUrl`: an approved file without an endpoint fails.
- Lambda handlers are keyed by their endpoints class, not the compiler's `<>c`.

## Steps

- [x] `Fixtures/GetEndpoint.cs` (serializable row + discovery), `Fixtures/DevDataUrl.cs` (URL from the dev data).
- [x] Rewrite `GetEndpointsTests`; remove `_urls` and `EveryGetEndpointHasAUrl`; add `NoUnusedSnapshots`.
- [x] `.claude/rules/tests.md`; remove from `backlog.md`.

## Verification

- `dotnet test --project tests/Api.IntegrationTests`: all pass; both approved snapshots unchanged.
- With `-preEnumerateTheories`, the test lists `GetMatchesSnapshot(endpoint: TaskEndpoints.GetTask (/tasks/{id:guid}))`
  and `… ListTasks (/tasks/)`, so rows round-trip through serialization.
- Temporary checks (reverted): a new `GET /tasks/{id:guid}/copy` was found and wrote a `.received.json` with no test
  edit; `GET /tasks/by/{name}` failed with "no TaskItem property for route parameter 'name'"; a stray
  `…TaskEndpoints.Gone.approved.json` failed `NoUnusedSnapshots`.

## Notes

- xUnit v3 4.x doesn't pre-enumerate theories by default, so Test Explorer shows one `GetMatchesSnapshot` node until it
  runs (results are still per endpoint). `preEnumerateTheories` in `xunit.runner.json` would list each one up front, at
  the cost of building the app on every discovery.
- Query strings and parameters that aren't entity properties aren't supported; add an override (endpoint metadata or
  a small dictionary in the test) when a real endpoint needs one.
