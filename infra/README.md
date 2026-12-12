# Infrastructure

| Stack | Contains | State container / key | Applied by |
| --- | --- | --- | --- |
| `bootstrap/` | State storage account, the Terraform identity's Azure roles, the environments' regional resource groups (vended) | `tfstate-bootstrap` / `bootstrap.tfstate` | You, **locally** |
| `.` | Shared platform: ACR, build identity, Container Apps environment per region | `tfstate` / `learning.tfstate` | `terraform-infra` (stage `shared`) |
| `environments/dev/`, `environments/prod/` | One environment: identities, Container Apps, Azure SQL, migration job, heartbeat function app | `tfstate` / `learning-<env>.tfstate` | `terraform-infra` (stages `dev`, `prod`) |

- **`infra` and environment changes:** open a PR to `main`. After merge, `terraform-infra` plans each stack (shared,
  dev, prod), waits for approval, then applies it.
- **`bootstrap` changes:** merge to `main`, then apply locally as a member of `sg-learning-terraform-admins` (see
  *Changing bootstrap*).

Set everything up once by following steps 1–6 in order.

## Names used by hand

The pipeline YAML refers to these names, so they must match exactly.

| Kind | Name | Used by |
| --- | --- | --- |
| Entra group | `sg-learning-terraform-admins` | bootstrap (state access), approvals |
| Service connection | `sc-learning-terraform` | `pipelines/vars/shared.yml` |
| Service connection | `sc-learning-build` (created by Terraform) | `pipelines/vars/shared.yml` |
| Service connection | `sc-learning-deploy-dev`, `sc-learning-deploy-prod` (created by Terraform) | `pipelines/vars/dev.yml`, `prod.yml` |
| Environment | `terraform-infra`, `terraform-infra-dev`, `terraform-infra-prod` | `pipelines/terraform-infra.yml` |
| Environment | `app-dev-eastus2`, `app-prod-eastus2` (`app-<env>-<region>`) | `pipelines/api-deploy.yml`, `pipelines/heartbeat-build-deploy.yml` |
| Pipeline | `terraform-infra` (folder `\infra`) | — |
| Pipeline | `api-build-push` (folder `\app`) | `pipelines/api-deploy.yml` (resource trigger) |
| Pipeline | `api-deploy` (folder `\app`) | — |
| Pipeline | `heartbeat-build-deploy` (folder `\app`) | — |

## 1. Click-ops (before the first bootstrap)

Requires Entra Global Administrator (or Application + Groups Administrator), Owner on the subscription, and
Project Collection Administrator in Azure DevOps.

1. **Admin group** — people who may run Terraform locally and approve applies:

   ```sh
   az ad group create --display-name sg-learning-terraform-admins --mail-nickname sg-learning-terraform-admins \
     --description "Learning: Terraform admins"
   az ad group member add --group sg-learning-terraform-admins --member-id "$(az ad signed-in-user show --query id -o tsv)"
   az ad group show --group sg-learning-terraform-admins --query id -o tsv   # → admin_group_object_id
   ```

2. **Terraform identity + service connection** — *Project settings → Service connections → New service connection
   → Azure Resource Manager*:
   - Identity type: **App registration (automatic)**, Credential: **Workload identity federation**
   - Scope level: **Subscription**, Resource group: *(empty)*
   - Name: **`sc-learning-terraform`**
   - **Leave "Grant access permission to all pipelines" unchecked.** You permit `terraform-infra` on its first run.

   Then get the service principal's object ID: open the connection → *Manage App registration* → *Overview* →
   *Managed application in local directory* → **Object ID**, or:

   ```sh
   az ad sp show --id <Service Principal Id shown on the connection> --query id -o tsv   # → terraform_principal_object_id
   ```

   Optionally rename the app registration (*Entra ID → App registrations*) to `sp-learning-terraform`. Never add a
   client secret to it.

3. **Azure DevOps access** — *Organization settings → Users*:
   - **Add users** → the `sc-learning-terraform` service principal → Access level **Basic** → project **Learning** →
     group **Endpoint Creators**.
     - If the group picker doesn't offer Endpoint Creators, pick **Readers**, then add the service principal under
       *Project settings → Permissions → Endpoint Creators → Members → Add*.
     - Don't use **Contributors** (more rights than needed).
     - If an apply later fails with a permission error on a service connection, use **Project Administrators**.
   - **Group rules → Add group rule** → `sg-learning-terraform-admins` → Access level **Basic** → project **Learning**
     → group **Project Administrators**.

4. Put both object IDs in `bootstrap/bootstrap.auto.tfvars`, then `az logout && az login` so your token includes the
   new group membership.

## 2. Bootstrap (local)

```sh
export ARM_SUBSCRIPTION_ID=$(az account show --query id -o tsv)

# 1. Bootstrap with local state (the storage account doesn't exist yet)
cd infra/bootstrap
rm -rf .terraform                          # drop any cached backend from an earlier setup
printf 'terraform {\n  backend "local" {}\n}\n' > backend_override.tf
terraform init
terraform apply

# 2. Move bootstrap state into the storage account it just created
cd ..
cp backend.hcl.example backend.hcl        # fill in from: terraform -chdir=bootstrap output
cd bootstrap
rm backend_override.tf
terraform init -migrate-state -backend-config=../backend.hcl
terraform plan                            # must say: No changes
rm terraform.tfstate terraform.tfstate.backup
```

## 3. `terraform-infra` pipeline (Azure DevOps, by hand)

Do these **in this order**: if a pipeline runs before its environment exists, Azure DevOps creates the environment
without the approval, and the first Apply runs unapproved.

1. **Pipeline variables** — in `pipelines/vars/shared.yml`, set:

   | Variable | Value |
   | --- | --- |
   | `backendResourceGroup` | `terraform -chdir=bootstrap output -raw resource_group_name` |
   | `backendStorageAccount` | `terraform -chdir=bootstrap output -raw storage_account_name` |
   | `terraformServiceConnectionId` | ID of `sc-learning-terraform`: open it, the URL ends in `resourceId=<id>` |

   Commit and push to `main`.

2. **Environments** — *Pipelines → Environments → New environment* → name **`terraform-infra`**, Resource *None*.
   Repeat for **`terraform-infra-dev`** and **`terraform-infra-prod`**. On each: *⋮ → Approvals and checks → + →
   Approvals*:
   - Approvers: **`[Learning]\Project Administrators`**
   - Instructions: *Review the Plan stage output before approving.*
   - Timeout: 1 day
   - *Advanced:* tick **Allow approvers to approve their own runs** while you're the only approver.

3. **Pipeline** — *Pipelines → New pipeline → Azure Repos Git → Learning → Existing Azure Pipelines YAML file* →
   `/pipelines/terraform-infra.yml` → **Save** (from the *Run* dropdown, not Run). Then *⋮ → Rename/move* → name
   **`terraform-infra`**, folder **`\infra`**.

4. **Run** it. The first run asks you to **Permit** the service connection and each environment. Approve each Apply
   after reviewing its plan.

   The apps start from `api:latest`, which step 4 pushes. On a rebuild from scratch, reject the `dev` Apply on this
   first run, and re-run the pipeline after step 4.

If the `shared` Apply fails with `MaxNumberOfRegionalEnvironmentsInSubExceeded`, another Container Apps environment
already uses the region's quota (one per region). Check with:

```sh
MSYS_NO_PATHCONV=1 az rest --method get --query "value[?name.value=='ManagedEnvironmentCount']" \
  --url "https://management.azure.com/subscriptions/$(az account show --query id -o tsv)/providers/Microsoft.App/locations/eastus2/usages?api-version=2024-03-01"
```

## 4. `api-build-push` pipeline (Azure DevOps, by hand)

1. **Pipeline variables** — in `pipelines/vars/shared.yml`, set `acrName` to
   `az acr list -g rg-learning --query "[0].name" -o tsv`. Commit and push to `main`.

2. **Pipeline** — *New pipeline* → `/pipelines/api-build-push.yml` → **Save** → rename to **`api-build-push`**,
   folder **`\app`**. **Run** it once and **Permit** the `sc-learning-build` service connection.

Check the result:

```sh
az acr show --name <acr-name> --query "{sku:sku.name, location:location}" -o table   # Basic, eastus2
az acr repository show-tags --name <acr-name> --repository api
az acr repository show --name <acr-name> --image api:<tag> --query changeableAttributes   # writeEnabled: false
```

## 5. `api-deploy` pipeline (Azure DevOps, by hand)

Needs the dev and prod stacks applied (step 3).

1. **Environments** — create **`app-dev-eastus2`** and **`app-prod-eastus2`** (Resource *None*) **before** the
   first run. On **`app-prod-eastus2`**, add an **Approval** like in step 3 (*Instructions: Check the app in dev
   before approving.*).

2. **Pipeline** — *New pipeline* → `/pipelines/api-deploy.yml` → **Save** → rename to **`api-deploy`**, folder
   **`\app`**. **Run** it once (it deploys the latest `api-build-push` run) and **Permit**
   `sc-learning-deploy-dev`, `sc-learning-deploy-prod` and both environments.

Check the result:

```sh
fqdn=$(az containerapp show -n ca-learning-api-prod-eus2 -g rg-learning-prod-eastus2 \
  --query properties.configuration.ingress.fqdn -o tsv)
curl "https://$fqdn/tasks"
az containerapp show -n ca-learning-api-prod-eus2 -g rg-learning-prod-eastus2 \
  --query "properties.template.containers[0].image" -o tsv   # <acr>.azurecr.io/api:<YYYYMMDD>.<n>
```

To roll back, *Run pipeline* on `api-deploy` → *Resources* → `build` → pick an older `api-build-push` run.

## 6. `heartbeat-build-deploy` pipeline (Azure DevOps, by hand)

Needs the dev and prod stacks applied (step 3) and the environments from step 5.

1. **Pipeline** — *New pipeline* → `/pipelines/heartbeat-build-deploy.yml` → **Save** → rename to
   **`heartbeat-build-deploy`**, folder **`\app`**. **Run** it once and **Permit** `sc-learning-deploy-dev`,
   `sc-learning-deploy-prod` and both environments.

Check the result, then run the function once by hand with the master key. Not from the portal: *Code + Test →
Test/Run* answers `202`, but nothing shows (its live logs don't support `telemetryMode: OpenTelemetry`).

```sh
app=func-learning-heartbeat-dev-eus2 rg=rg-learning-dev-eastus2
az functionapp function list -n "$app" -g "$rg" --query "[].name" -o tsv
key=$(az functionapp keys list -n "$app" -g "$rg" --query masterKey -o tsv)
curl -X POST "https://$app.azurewebsites.net/admin/functions/WriteHeartbeat" \
  -H "x-functions-key: $key" -H "Content-Type: application/json" -d '{"input":""}'   # 202, runs at once
unset key
```

Its runs and logs are in Application Insights `appi-learning-heartbeat-<env>-eus2`:

```kusto
traces | where message startswith "Wrote heartbeat" | order by timestamp desc
```

Send one through the queue with the API, then check that the queue is empty (`activeMessageCount` and
`deadLetterMessageCount` 0):

```sh
fqdn=$(az containerapp show -n ca-learning-api-dev-eus2 -g "$rg" --query properties.configuration.ingress.fqdn -o tsv)
curl -X POST "https://$fqdn/heartbeats"   # 202 {"messageId":"…"}, in the function's "Wrote heartbeat" log
az servicebus queue show -n heartbeats --namespace-name sbns-learning-dev-eus2 -g "$rg" --query countDetails
```

To roll back, *Run pipeline* on `heartbeat-build-deploy` with an older commit.

## Database

Migration job output (Log Analytics workspace `log-learning-eus2`):

```kusto
ContainerAppConsoleLogs_CL | where ContainerJobName_s == 'caj-learning-migrate-dev-eus2' | order by TimeGenerated desc
```

**Query a database yourself (break-glass):** make yourself the Entra admin and open the firewall to your IP, then
re-run `terraform-infra` to set the admin back, and delete the rule:

```sh
env=dev
rg=rg-learning-$env-centralus
server=$(az sql server list -g "$rg" --query "[0].name" -o tsv)
MSYS_NO_PATHCONV=1 az sql server ad-admin create -g "$rg" -s "$server" \
  --display-name "$(az ad signed-in-user show --query userPrincipalName -o tsv)" \
  --object-id "$(az ad signed-in-user show --query id -o tsv)"
ip=$(curl -s https://api.ipify.org)
az sql server firewall-rule create -g "$rg" -s "$server" -n break-glass --start-ip-address "$ip" --end-ip-address "$ip"
sqlcmd -S "$server.database.windows.net" -d "sqldb-learning-$env" --authentication-method ActiveDirectoryAzCli  # go-sqlcmd
az sql server firewall-rule delete -g "$rg" -s "$server" -n break-glass
```

**Moving the databases to another region** (`database_location` in `modules/environment`; recreates them empty):
first check that the subscription may create SQL servers there. `Available` means yes; `Visible` with a reason
needs a support request.

```sh
MSYS_NO_PATHCONV=1 az rest --method get --query "{status:status, reason:reason}" \
  --url "https://management.azure.com/subscriptions/$(az account show --query id -o tsv)/providers/Microsoft.Sql/locations/eastus2/capabilities?api-version=2023-08-01"
```

## Changing bootstrap

Merge the change to `main` first, then from an up-to-date `main`:

```sh
export ARM_SUBSCRIPTION_ID=$(az account show --query id -o tsv)
cd infra/bootstrap
terraform init -backend-config=../backend.hcl
terraform plan
terraform apply
```

**A new environment or app region:** add it to `environments` / `app_locations` in `bootstrap/variables.tf` and apply
bootstrap **before** the `terraform-infra` run that uses it.

## Break-glass for infra (local run)

If `terraform-infra` can't run (e.g. a broken service connection), apply locally. You also need an Azure DevOps PAT
with *Project and Team (read)* and *Service Connections (read, query & manage)*:

```sh
export ARM_SUBSCRIPTION_ID=$(az account show --query id -o tsv)
read -rs AZDO_PERSONAL_ACCESS_TOKEN && export AZDO_PERSONAL_ACCESS_TOKEN
cd infra
terraform init -backend-config=backend.hcl
terraform plan
terraform apply
```

The dev and prod stacks also need the ACR name:

```sh
cd infra/environments/dev                  # or prod
terraform init -backend-config=../../backend.hcl
terraform plan -var acr_name=<acrName from pipelines/vars/shared.yml>
```

Re-run `terraform-infra` afterwards so its environment history reflects the current state.
