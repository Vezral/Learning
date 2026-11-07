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
- **Route and query values declared on the endpoint** (like the other project's `ActionTestRouteParameter` /
  `ActionTestQueryParameter`): `[TestRouteValue]` / `[TestQueryValue]` (`src/Api/Common`) on a handler method,
  which minimal APIs add to the endpoint metadata. A `.WithTestOption(x => x.WithTestRouteValue(…)
  .WithTestQueryValue(…))` builder for lambdas was added, then removed while nothing used it. `TestUrl` binds them
  with ASP.NET's `TemplateBinderFactory` (constraints; values that aren't route parameters become the query string)
  and fails on a route parameter without a value, a value without a parameter, or the same name twice.
- **`[TestIgnore("reason")]`** (the other project's `ActionTestIgnore`): the row gets xUnit's `Skip`, so the endpoint
  shows as skipped with its reason, and `NoUnusedSnapshots` treats a leftover snapshot of it as unused.
- **Dropped: route values by convention** (first row of the 200 response's entity, each parameter from the property
  of the same name). It worked, but it hid which row a snapshot shows, read the database to build a URL, and needed
  an override anyway for query strings and parameters that aren't entity properties. Explicit values are one line per
  parameter and say exactly what the snapshot is of.
- **`NoUnusedSnapshots`** replaces `EveryGetEndpointHasAUrl`: an approved file without an endpoint fails.
- Lambda handlers are keyed by their endpoints class, not the compiler's `<>c`.

## Steps

- [x] `Fixtures/GetEndpoint.cs` (serializable row + discovery), `Fixtures/TestUrl.cs` (URL from the endpoint's test values).
- [x] Rewrite `GetEndpointsTests`; remove `_urls` and `EveryGetEndpointHasAUrl`; add `NoUnusedSnapshots`.
- [x] `TestRouteValueAttribute` / `TestQueryValueAttribute` / `TestIgnoreAttribute` (`src/Api/Common`);
  `[TestRouteValue]` on `TaskEndpoints.Get`.
- [x] `.claude/rules/tests.md`, `api.md`; remove from `backlog.md`.

## Verification

- `dotnet test --project tests/Api.IntegrationTests`: all pass; both approved snapshots unchanged.
- With `-preEnumerateTheories`, the test lists `GetMatchesSnapshot(endpoint: TaskEndpoints.GetTask (/tasks/{id:guid}))`
  and `… ListTasks (/tasks/)`, so rows round-trip through serialization.
- Temporary checks (reverted): a lambda `GET /tasks/{id:guid}/echo` with `.WithTestOption(…)` (one route, two query
  values; the builder since removed) was found and wrote a `.received.json` with all three values; one without a value for `{id}` failed with
  "has no test value for route parameter: id"; a route value `nope` on a route without parameters failed; a stray
  `…TaskEndpoints.Gone.approved.json` failed `NoUnusedSnapshots`; a `[TestIgnore]` endpoint was reported as skipped
  and wrote no snapshot; two `[TestRouteValue]`s for `id`/`ID` failed with "has more than one test value for: id".

## Notes

- xUnit v3 4.x doesn't pre-enumerate theories by default, so Test Explorer showed one `GetMatchesSnapshot` node until
  it ran. Turned on `preEnumerateTheories` (`tests/Api.IntegrationTests/xunit.runner.json`): starting the app at
  discovery takes discovery from ~0.15 s to ~0.29 s; turn it off if that grows into a problem.
