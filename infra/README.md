# Infrastructure

| Stack | Contains | State container / key | Pipeline |
| --- | --- | --- | --- |
| `bootstrap/` | State storage account and its containers, state access for the admin group, Azure roles for the Terraform identity | `tfstate-bootstrap` / `bootstrap.tfstate` | none — **run locally** |
| `.` | Shared platform: resource group `rg-learning`, Basic ACR (`eastus2`), build identity + its federated credential + role assignments + `sc-learning-build`, and per app region `rg-learning-<region>` with a Container Apps environment + Log Analytics workspace shared by dev and prod (`container-apps.tf`) | `tfstate` / `learning.tfstate` | `terraform-infra` (stage `shared`) |
| `environments/dev/`, `environments/prod/` | One environment each (`modules/environment`): global `rg-learning-<env>` with the app identity (`AcrPull`) and the deploy identity + its federated credential + role assignments + `sc-learning-deploy-<env>`, and per region (`rg-learning-<env>-<region>`, `modules/app-region`) the API Container App. Also the Azure SQL server + free-offer database in `rg-learning-<env>-centralus`, and the migration job (eastus2) with its identity (`database.tf`) | `tfstate` / `learning-<env>.tfstate` | `terraform-infra` (stages `dev`, `prod`) |

Bootstrap holds the state store and the Terraform identity's own permissions, which no stack it applies may grant
to itself. Every other resource group and role assignment is in the shared platform stack (`.`).

- The Terraform identity can read and write the `tfstate` container only; bootstrap's own state is reachable by the
  admin group only.
- It may grant **any role except a deny-list** (`denied_roles` in `bootstrap/terraform-identity.tf`): privileged
  administrator roles and the storage roles that could reach the state store. New roles for `infra` need no
  bootstrap change.

All global resources live in **eastus2**. The dev and prod Container Apps run in **eastus2 only for now**, and
scale to zero when idle. The free-trial subscription allows only one Container Apps environment per region (and few
in total), so dev and prod share one per region (`cae-learning-eus2` in `rg-learning-eastus2`, from the shared
stack). Their apps, identities and resource groups stay separate. Any other Container Apps environment in the
region, e.g. a leftover per-environment one, makes the shared one fail with
`MaxNumberOfRegionalEnvironmentsInSubExceeded`. Check usage with:

```sh
MSYS_NO_PATHCONV=1 az rest --method get --query "value[?name.value=='ManagedEnvironmentCount']" \
  --url "https://management.azure.com/subscriptions/$(az account show --query id -o tsv)/providers/Microsoft.App/locations/eastus2/usages?api-version=2024-03-01"
```

To add southeastasia once the quota allows it, add it to `app_locations` (`variables.tf`), `locations`
(`modules/environment/variables.tf`) and the regions in `pipelines/api-deploy.yml`.

There is only one subscription, so every stack (shared, dev and prod) is applied by the same Terraform identity
(`sc-learning-terraform`), and dev and prod are separated by resource group. Each environment has its own state,
its own approval environment and its own deploy identity, which can only update that environment's apps. With a
subscription per environment, each would get its own Terraform identity too (see `CLAUDE.md`).

- **`infra` changes** go through a PR to `main`: `terraform-infra` runs **Plan**, waits for approval on the
  `terraform-infra` environment, then **Apply**s the saved plan, and does the same for dev
  (`terraform-infra-dev`) and then prod (`terraform-infra-prod`). A stack with no changes skips its Apply, and the
  next stack is planned right away. *Pipelines → Environments* shows when each was last applied.
- **`bootstrap` changes** are applied locally by a member of `sg-learning-terraform-admins`, after the change is
  merged to `main` (see *Changing bootstrap*). Its state is remote and state-locked (blob lease), so only one person
  can apply at a time.

Azure DevOps pipelines, environments and approvals are set up **by hand, once**, following the steps below.
The one Azure DevOps object Terraform creates is the **service connection of each restricted identity** (e.g.
`sc-learning-build`). It is the other half of the identity's federated credential, so creating both in one apply avoids
a hand-off between the portal and Terraform. The values pipelines need from Azure (state store, ACR name, service
connection ID) are committed in `pipelines/vars/shared.yml`, a variable template, so they are reviewed in PRs.

Highest-level identities and groups (the admin group, the Terraform identity and its `sc-learning-terraform`
connection) are click-ops, and bootstrap only references them by object ID. Restricted identities, such as the ACR
build identity, are created by the `infra` stack (see `CLAUDE.md`).

The ACR is Basic (cheapest tier, no geo-replication). Workloads outside eastus2 pull cross-region. To geo-replicate
later, set `acr_sku = "Premium"` and `replica_locations` in `variables.tf`.

## Names used by hand

The pipeline YAML refers to these names, so they must match exactly.

| Kind | Name | Used by |
| --- | --- | --- |
| Entra group | `sg-learning-terraform-admins` | bootstrap (state access), approvals |
| Service connection | `sc-learning-terraform` | `pipelines/vars/shared.yml` |
| Service connection | `sc-learning-build` (created by Terraform) | `pipelines/vars/shared.yml` |
| Service connection | `sc-learning-deploy-dev`, `sc-learning-deploy-prod` (created by Terraform) | `pipelines/vars/dev.yml`, `prod.yml` |
| Environment | `terraform-infra`, `terraform-infra-dev`, `terraform-infra-prod` | `pipelines/terraform-infra.yml` |
| Environment | `app-dev-eastus2`, `app-prod-eastus2` (`app-<env>-<region>`) | `pipelines/api-deploy.yml` |
| Pipeline | `terraform-infra` (folder `\infra`) | — |
| Pipeline | `api-build-push` (folder `\app`) | `pipelines/api-deploy.yml` (resource trigger) |
| Pipeline | `api-deploy` (folder `\app`) | — |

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

   This creates the app registration, its federated credential and **Contributor** on the subscription. Then get the
   service principal's object ID: open the connection → *Manage App registration* → *Overview* → *Managed application
   in local directory* → **Object ID**, or:

   ```sh
   az ad sp show --id <Service Principal Id shown on the connection> --query id -o tsv   # → terraform_principal_object_id
   ```

   Optionally rename the app registration (*Entra ID → App registrations*) to `sp-learning-terraform`.
   It must never get a client secret (*Certificates & secrets* stays empty).

3. **Azure DevOps access** — *Organization settings → Users*:
   - **Add users** → the `sc-learning-terraform` service principal → Access level **Basic** → project **Learning** →
     group **Endpoint Creators** (a built-in project group). That is all it needs to create `sc-learning-build`. It
     becomes that connection's administrator, so it can also update and delete it, but no other connection.
     - If the dialog's group picker doesn't offer Endpoint Creators, pick **Readers** there. Then add the service
       principal under *Project settings → Permissions → Endpoint Creators → Members → Add*.
     - Avoid **Contributors**: it also includes Endpoint Creators by default, but adds rights to code, work items
       and pipelines that Terraform doesn't need.
     - If an apply still fails with a permission error on the connection, use **Project Administrators** instead.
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

Do these **in this order**. If a pipeline runs before its environment exists, Azure DevOps creates the environment
without the approval check, and the first Apply runs unapproved.

1. **Pipeline variables** — in `pipelines/vars/shared.yml`, set:

   | Variable | Value |
   | --- | --- |
   | `backendResourceGroup` | `terraform -chdir=bootstrap output -raw resource_group_name` |
   | `backendStorageAccount` | `terraform -chdir=bootstrap output -raw storage_account_name` |
   | `terraformServiceConnectionId` | ID of `sc-learning-terraform`: open it, the URL ends in `resourceId=<id>` |

   None of these is secret. Commit and push to `main`.

2. **Environments** — *Pipelines → Environments → New environment* → name **`terraform-infra`**, Resource *None*.
   Repeat for **`terraform-infra-dev`** and **`terraform-infra-prod`**. On each: *⋮ → Approvals and checks → + →
   Approvals*:
   - Approvers: **`[Learning]\Project Administrators`** (contains `sg-learning-terraform-admins`)
   - Instructions: *Review the Plan stage output before approving.*
   - Timeout: 1 day
   - *Advanced:* tick **Allow approvers to approve their own runs**. This is a solo learning repo; untick it once
     there are separate reviewers.

3. **Pipeline** — *Pipelines → New pipeline → Azure Repos Git → Learning → Existing Azure Pipelines YAML file* →
   `/pipelines/terraform-infra.yml` → **Save** (from the *Run* dropdown, not Run). Then *⋮ → Rename/move* → name
   **`terraform-infra`**, folder **`\infra`**.

4. **Run** it. The first run asks you to **Permit** the service connection and each environment.
   Approve each Apply once you've reviewed its plan. `shared` creates the ACR, the build identity, its federated
   credential and the `sc-learning-build` service connection. `dev` and `prod` each create the environment's
   resource groups, identities, `sc-learning-deploy-<env>` and Container Apps.

   The apps start from `api:latest`, which step 4 pushes. On a rebuild from scratch, reject the `dev` Apply on this
   first run, and re-run the pipeline after step 4.

## 4. `api-build-push` pipeline (Azure DevOps, by hand)

1. **Pipeline variables** — in `pipelines/vars/shared.yml`, set `acrName` to
   `az acr list -g rg-learning --query "[0].name" -o tsv`. Commit and push to `main`.

2. **Pipeline** — *New pipeline* → `/pipelines/api-build-push.yml` → **Save** → rename to **`api-build-push`**,
   folder **`\app`**. **Run** it once and **Permit** the `sc-learning-build` service connection.

Check the result:

```sh
az acr show --name <acr-name> --query "{sku:sku.name, location:location}" -o table   # Basic, eastus2
az acr repository show-tags --name <acr-name> --repository api
```

## 5. `api-deploy` pipeline (Azure DevOps, by hand)

Deploys every successful `api-build-push` run on `main` to dev, then to prod after approval. In each environment it
first runs that build's migrations (`caj-learning-migrate-<env>-eus2`, see *Database*), then updates the app in every
region. Needs the dev and prod stacks applied (step 3).

1. **Environments** — create **`app-dev-eastus2`** and **`app-prod-eastus2`** (Resource *None*) **before** the
   first run. On **`app-prod-eastus2`**, add an **Approval** like in step 3 (*Instructions: Check the app in dev
   before approving.*). With a second region later, create `app-<env>-southeastasia` without an approval: it
   deploys once eastus2 is healthy, so there is still one approval per release.

2. **Pipeline** — *New pipeline* → `/pipelines/api-deploy.yml` → **Save** → rename to **`api-deploy`**, folder
   **`\app`**. **Run** it once (it deploys the latest `api-build-push` run) and **Permit**
   `sc-learning-deploy-dev`, `sc-learning-deploy-prod` and both environments.

Check the result:

```sh
terraform -chdir=infra/environments/prod output fqdns   # or: az containerapp list -g rg-learning-prod-eastus2
curl https://<fqdn>/tasks
az containerapp show -n ca-learning-api-prod-eus2 -g rg-learning-prod-eastus2 \
  --query "properties.template.containers[0].image" -o tsv   # <acr>.azurecr.io/api:<YYYYMMDD>.<n>
```

To roll back, *Run pipeline* on `api-deploy` → *Resources* → `build` → pick an older `api-build-push` run.

## Database

Each environment has one Azure SQL Database on the **free offer** (`sqldb-learning-<env>` on
`sql-learning-<env>-cus-<suffix>`, in `rg-learning-<env>-centralus`): serverless, it pauses when idle, and once the
month's free limit is used up it pauses until the next month instead of billing.

It is in **centralus**, not with the app in eastus2: the free-trial subscription can't create Azure SQL servers in
eastus2 (`ProvisioningDisabled`, also eastus, westus2 and others). Every query crosses regions (about 25–30 ms per
round trip). `database_location` (`modules/environment`) sets the region. Check where this subscription may create
servers with:

```sh
MSYS_NO_PATHCONV=1 az rest --method get --query "{status:status, reason:reason}"   --url "https://management.azure.com/subscriptions/$(az account show --query id -o tsv)/providers/Microsoft.Sql/locations/eastus2/capabilities?api-version=2023-08-01"
```

`Available` means it can; `Visible` with a reason means it can't without a support request (*Service and
subscription limits*). Moving the database recreates it (empty). A paused database takes up to
about a minute to resume on the next connection; the migrator, the app (EF Core retries) and the smoke test wait for
it. azurerm can't set the free offer yet, so the database is an `azapi_resource`.

- **Entra-only.** No SQL logins or passwords. The server's Entra admin is the migration job's identity
  (`id-learning-migrate-<env>`).
- **Migrations** are the T-SQL scripts in `Migrations/` (DbUp). `Schema/*.sql` run once each, in name order, and
  are recorded in `dbo.SchemaVersions`: add a new numbered script, never edit or rename one that has run.
  `Permissions/*.sql` run on every deployment and create the app identity's database user (`db_datareader` +
  `db_datawriter`, no DDL).
- **Where they run:** `api-build-push` builds `api-migrations:<tag>` next to `api:<tag>`. `api-deploy` sets that
  image on the environment's Container Apps job and starts it before updating the app, as the deploy identity
  (*Container Apps Jobs Contributor* on the job only). The job signs in to SQL as its managed identity. Its output is
  in Log Analytics (`log-learning-eus2`):

  ```kusto
  ContainerAppConsoleLogs_CL | where ContainerJobName_s == 'caj-learning-migrate-dev-eus2' | order by TimeGenerated desc
  ```

- **Network:** the firewall allows Azure services (Container Apps have no fixed outbound IPs), from any region,
  which is how the eastus2 app and job reach the centralus server. Once the Container Apps environment is
  VNet-integrated, a private endpoint replaces it; a `Microsoft.Sql` service endpoint can't, because it only reaches
  servers in its own region (CLAUDE.md, *Next ideas*).

To query a database yourself (break-glass), make yourself the Entra admin and open the firewall to your IP, then
re-run `terraform-infra` to set the admin back and delete the rule:

```sh
env=dev
rg=rg-learning-$env-centralus
server=$(az sql server list -g "$rg" --query "[0].name" -o tsv)
MSYS_NO_PATHCONV=1 az sql server ad-admin create -g "$rg" -s "$server"   --display-name "$(az ad signed-in-user show --query userPrincipalName -o tsv)"   --object-id "$(az ad signed-in-user show --query id -o tsv)"
az sql server firewall-rule create -g "$rg" -s "$server" -n break-glass   --start-ip-address "$(curl -s https://api.ipify.org)" --end-ip-address "$(curl -s https://api.ipify.org)"
sqlcmd -S "$server.database.windows.net" -d "sqldb-learning-$env" --authentication-method ActiveDirectoryAzCli  # go-sqlcmd
az sql server firewall-rule delete -g "$rg" -s "$server" -n break-glass
```

## Local development

Everything runs in Docker Compose (`compose.yaml`): SQL Server (data in the `sql-data` volume), then the migrations
(they create the database and apply new scripts, then exit), then the API at **http://localhost:9000**. HTTP only, as
in Azure, where the Container Apps ingress terminates TLS. Locally there is no Entra: the migrations and the API sign
in as `sa`, with the password from `.env`.

```sh
# Once. The password needs 8+ characters from three of: upper, lower, digits, symbols; avoid $ and ; (it goes into a
# connection string).
printf 'MSSQL_SA_PASSWORD=%s\n' '<password>' > .env    # gitignored

docker compose up -d --build     # sql → migrations → api; then Api/Api.http
docker compose logs -f api
docker compose down              # stop; the database stays in the volume
docker compose down -v           # also delete the database
```

**Debugging:** in VS Code, run **Containers: .NET Launch**. It runs the `compose: up (debug)` task, which adds
`compose.debug.yaml` (Debug build, and the .NET debugger mounted from the host's `~/.vsdbg`), and attaches to
`learning-api-1`. Breakpoints work in `Api/`. Stopping the debugger leaves the stack running (`compose: down` task).
It needs the Linux debugger in `~/.vsdbg/linux-x64/latest`, which the Container Tools extension installs the first
time you debug any container. To install it yourself (once):

```powershell
Invoke-WebRequest https://aka.ms/getvsdbgps1 -OutFile "$env:TEMP\GetVsDbg.ps1"
& "$env:TEMP\GetVsDbg.ps1" -Version latest -RuntimeID linux-x64 -InstallPath "$HOME\.vsdbg\linux-x64\latest"
# macOS/Linux: curl -sSL https://aka.ms/getvsdbgsh | bash /dev/stdin -v latest -r linux-x64 -l ~/.vsdbg/linux-x64/latest
```

If VS Code tasks fail with `C:Users…docker.EXE: command not found`, your default terminal is Git Bash, which
strips the backslashes from the Container Tools extension's commands. Set
`"terminal.integrated.automationProfile.windows": { "path": "pwsh.exe" }` in your user settings.

**Outside the containers** (`dotnet run`, the *.NET Core Launch (web)* configuration): SQL Server is published on
`localhost:1433`. Set the connection strings in user secrets, and run the migrations once yourself:

```sh
cs='Server=localhost,1433;Database=Learning;User Id=sa;Password=<password>;TrustServerCertificate=True'
dotnet user-secrets --project Migrations set ConnectionStrings:Database "$cs"
dotnet user-secrets --project Migrations set EnsureDatabase true   # creates the database (Terraform does in Azure)
dotnet user-secrets --project Api set ConnectionStrings:Database "$cs"

docker compose up -d --wait sql
dotnet run --project Migrations
dotnet run --project Api               # http://localhost:5126; set Api_HostAddress in Api/Api.http
```

## Changing bootstrap

Bootstrap has no pipeline: it holds the state store and the Terraform identity's own permissions, so it is applied
by a person, not by the identity it configures. Merge the change to `main` first, then from an up-to-date `main`:

```sh
export ARM_SUBSCRIPTION_ID=$(az account show --query id -o tsv)
cd infra/bootstrap
terraform init -backend-config=../backend.hcl
terraform plan
terraform apply
```

## Break-glass for infra (local run)

If `terraform-infra` can't run (e.g. a broken service connection), apply `infra` locally. It also needs an Azure
DevOps PAT with *Project and Team (read)* and *Service Connections (read, query & manage)*:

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

Re-run the `terraform-infra` pipeline afterwards so the environment history reflects the current state.
