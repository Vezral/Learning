---
paths:
  - "infra/**"
---

# Terraform (`infra/`)

Terraform for Azure. The runbook (manual steps, in order) is `infra/README.md`. Paths below are relative to `infra/`.

## Stacks

- `bootstrap/` — state store (storage account; `tfstate` container for the pipeline-applied stacks, the only one the
  Terraform identity can reach; `tfstate-bootstrap` for its own state, admin group only), the Terraform identity's
  Azure roles (`terraform-identity.tf`: state access, RBAC Administrator with the deny-list) and **resource-group
  vending** (`environments.tf`): `rg-learning-<env>-<region>` for every `environments` × `app_locations`, each with a
  second RBAC Administrator assignment for the Terraform identity that allows only `vended_roles` (Storage Blob Data
  Owner) there. Nothing else: every other resource group and role assignment is in `infra` or an environment stack.
  - **Always applied locally** by a member of the admin group, never by a pipeline: it holds the Terraform identity's
    own access, so that identity must not apply it.
- `.` (`infra`) — shared platform: `rg-learning` (Basic ACR, build identity + federated credential + role assignments
  + `sc-learning-build` in `devops.tf`) and per app region `rg-learning-<region>` with the shared Container Apps
  environment `cae-learning-<eus2|sea>` and its Log Analytics workspace (`container-apps.tf`).
- `environments/dev/`, `environments/prod/` — thin root stacks (own backend key, providers) calling
  `modules/environment` with `env = "<env>"`; they differ only in those two values.
- `modules/environment/` — global `rg-learning-<env>` (identities); the regional RGs are looked up (`data`, vended by
  bootstrap); app identity (`AcrPull`);
  deploy identity + federated credential + role assignments + `sc-learning-deploy-<env>`; `app-region` per region.
  `database.tf`: in `database_location` (centralus, own `rg-learning-<env>-centralus` when no app runs there) the SQL
  server `sql-learning-<env>-cus-<suffix>` (Entra admin = migrate identity) and free-offer database
  `sqldb-learning-<env>` (`azapi_resource`); the migrate identity `id-learning-migrate-<env>` (`AcrPull`) and, in the
  first app region, the migration job `caj-learning-migrate-<env>-eus2` (image owned by `api-deploy`).
  `heartbeat.tf`: in the first app region's vended group, the heartbeat function (`src/Functions/Heartbeat`):
  identity `id-learning-heartbeat-<env>`, keyless storage `stlearninghb<env><suffix>` (host storage + `app-package`
  deployment container, Storage Blob Data Owner), Application Insights `appi-learning-heartbeat-<env>-eus2` on the
  shared workspace (Entra ingestion only, Monitoring Metrics Publisher), FC1 plan and
  `func-learning-heartbeat-<env>-eus2`; the deploy identity gets Website Contributor on it (code owned by
  `heartbeat-build-deploy`).
  `service-bus.tf`: in the same group, the Basic namespace `sbns-learning-<env>-eus2` (local auth off: Entra ID only)
  and its `heartbeats` queue; on the queue, Azure Service Bus Data Sender for the app identity and Data Receiver for
  the heartbeat identity (enough for Flex Consumption to scale from zero on the queue). Both apps get the same
  `ServiceBus__fullyQualifiedNamespace/__credential/__clientId` settings plus `HeartbeatQueue`.
- `modules/app-region/` — the API Container App `ca-learning-api-<env>-<eus2|sea>` in the region's shared
  environment. Image set once (`api:latest`), then owned by `api-deploy` (`ignore_changes`).
  `ConnectionStrings__Database` (app identity, no secret) and the Service Bus settings are environment variables.

`infra` and the environment stacks run only through `terraform-infra`; local runs are break-glass
(`infra/README.md`).

## Rules

- **Multi-region by design:** regional resources `for_each` over a list of regions (`app_locations` in
  `variables.tf`, `locations` in `modules/environment`), even while it holds only eastus2. Adding a region means
  extending lists (plus `app_locations` in `bootstrap/variables.tf` and the regions in `pipelines/api-deploy.yml`),
  not restructuring.
- **Never put a global resource in a regional resource group** (`…-<region>`); global ones go in `rg-learning`,
  `rg-learning-<env>` or `rg-learning-tfstate`, all in eastus2.
- **The Terraform identity may grant any role except `denied_roles`** (`bootstrap/terraform-identity.tf`: privileged
  admin roles and storage roles that reach the state store). Other roles need no bootstrap change. Before granting a
  role that can read secrets or keys, check whether it reaches the state store; if so, add it to the list (bootstrap,
  applied locally). **Exception:** `vended_roles` (`bootstrap/environments.tf`) may be granted inside a vended
  `rg-learning-<env>-<region>`; a resource needing one goes in that group, never in a group the environment creates.
- **Restricted identities get their service connection from Terraform** (`azuredevops` provider): the connection's
  issuer/subject feed the federated credential in the same apply. The Terraform identity is only an *Endpoint
  Creator* in Azure DevOps; pipeline permissions are granted by hand (*Permit* on first run).
- **One identity per job and environment, named after the job** (`build`, `deploy-<env>`, `migrate-<env>`). Apps
  pull images with their own managed identity (`AcrPull`).
- **No management locks:** the state store has `prevent_destroy`, blob versioning and soft delete (a `CanNotDelete`
  lock also blocked role-assignment changes on it).
- **Reference people and admins by Entra group object ID** (tfvars), never by user.

## Gotchas

- **Resource providers are registered explicitly** (`resource_provider_registrations = "none"` +
  `resource_providers_to_register` in each `providers.tf`); a new resource type needs its provider added.
- **Storage accounts have shared keys disabled** (`shared_access_key_enabled = false`), so every stack with one sets
  `storage_use_azuread = true` on its azurerm provider. A new one goes in a vended group if an identity needs a
  data role on it.
- **Each stack sets its own state `container_name` and `key` in its backend block**; `backend.hcl` and the pipeline
  pass only the resource group and storage account (a `container_name` there would override the stack's).
- **The SQL free offer needs `azapi`** (`useFreeLimit` isn't in azurerm 4.81). Moving to azurerm later needs
  `removed`/`import`, not a recreate. The database is serverless: it pauses when idle (resuming takes up to a
  minute; the migrator, EF Core retries and the smoke test wait for it) and pauses until next month once the free
  limit is used, instead of billing. Moving it to another region recreates it empty.
- **Flex Consumption function apps are `azapi_resource` (`Microsoft.Web/sites`), not
  `azurerm_function_app_flex_consumption`**: azurerm (4.81, unchanged in 5.x) always writes an `AzureWebJobsStorage`
  connection string (empty key with identity auth), which the host prefers over `AzureWebJobsStorage__*`, so host
  storage, keys and timers fail. With azapi, `siteConfig.appSettings` is the complete list; basic publishing auth is
  off through `azapi_update_resource` on `basicPublishingCredentialsPolicies`. Declare the
  `hidden-link: /app-insights-resource-id` tag: the portal adds it to link Application Insights, and azapi would
  otherwise plan its removal. azapi compares `body` strings exactly, so write resource IDs in the casing Azure
  returns (`serverFarmId` with `serverfarms`), or every plan shows a change.
- **The SQL firewall allows Azure services** (Container Apps have no fixed outbound IPs) until a private endpoint
  replaces it (`docs/tasks/backlog.md`).
- **SQL servers can't be created in eastus2** on this subscription (`ProvisioningDisabled`; also eastus,
  northcentralus, southcentralus, westcentralus, westus2), hence centralus. Move with `database_location` if lifted.
- **One Container Apps environment per region in the whole subscription**
  (`MaxNumberOfRegionalEnvironmentsInSubExceeded`, few globally), hence one shared by dev and prod. Target: one per
  environment and region in `modules/app-region`.
- **Container Apps Contributor doesn't cover jobs** (`Microsoft.App/jobs/*`): the deploy identity has *Container Apps
  Jobs Contributor* on the migration job and *Managed Identity Operator* on the migrate identity; plus Container Apps
  Contributor on the shared environment for its join check.
- **An Entra admin or database user for a managed identity uses its client ID**, not its object ID.
- **A new environment or app region needs a local bootstrap apply first**: add it to `environments` /
  `app_locations` in `bootstrap/variables.tf` (the environment stack only looks its regional groups up). The
  database's own group (`rg-learning-<env>-centralus`, no app there) stays in the environment stack.
- **Container App names are at most 32 characters**: short region codes (`local.location_short` in
  `modules/environment`); a new region needs a code.
- **The apps' first revision pulls `api:latest`** and **the migration job starts from a public placeholder image**:
  on a rebuild, run `api-build-push` before approving the first dev Apply.
- **The environment stacks get `TF_VAR_acr_name`** from `acrName` in `pipelines/vars/shared.yml`; locally pass
  `-var acr_name=…`.
- **After a rebuild** the state account and ACR get new random suffixes and service connections new IDs: update
  `pipelines/vars/*.yml`.
