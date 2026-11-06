# Backlog

Work not started yet, roughly in priority order. When starting one, give it a task file (`README.md`) and remove it
here.

## Next

- **`justfile`** at the repo root for routine local commands, like npm scripts: `up` (`docker compose up -d
  --build`), `down`, `db-reset` (`down -v` + `up`), `logs` (`docker compose logs -f api`). Document installing `just`
  and the recipes in `README.md` (*Running the app locally*).
- **VNet-integrate the shared Container Apps environments**: `vnet-learning-<region>` in `rg-learning-<region>`, a
  delegated subnet with an NSG, a workload-profiles environment with the Consumption profile; apps stay public. Free,
  but recreates the environment and its apps (quota: one per region).
- **Close the SQL firewall** ("Allow Azure services" admits any Azure IP, any tenant), after VNet integration: a
  **private endpoint** per SQL server (one per environment) in a subnet of `vnet-learning-eastus2`, a
  `privatelink.database.windows.net` private DNS zone linked to the VNet, and public network access disabled on the
  server (~$7–8/month per endpoint plus data; it may live in `rg-learning-<env>-eastus2` while the server stays in
  centralus). **Not a `Microsoft.Sql` service endpoint**: it only reaches servers in the subnet's own region (the
  databases are in centralus, the apps in eastus2). Break-glass from a laptop then needs a temporary public rule or a
  VPN. ACR and state storage stay on public endpoints with Entra auth (private endpoints need ACR Premium and agents
  inside the VNet).


## Later

- **southeastasia** once the subscription allows more Container Apps environments: extend `app_locations`
  (`infra/variables.tf`), `locations` (`infra/modules/environment`) and the regions in `pipelines/api-deploy.yml`.
- **Front Door and ACR geo-replication** (Premium: `acr_sku`, `replica_locations`) once a second region is live.
- **A subscription per environment**: each environment stack gets its own Terraform identity, service connection and
  state container (bootstrap), with subscription scopes instead of resource-group scopes.
- **SQL in eastus2** (`database_location`) if a support request lifts `ProvisioningDisabled`.
- **azurerm instead of azapi for the free-offer database** once `azurerm_mssql_database` supports `useFreeLimit`
  (`removed`/`import`, not a recreate).

## Deferred

- OCI *annotations* (`docker buildx --annotation`) so the commit shows in the ACR portal.
- A push step that fails if the tag already exists (the `.n` counter restarts if the pipeline is recreated).
