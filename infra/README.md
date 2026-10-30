# Infrastructure

| Stack | Contains | State container / key | Pipeline |
| --- | --- | --- | --- |
| `bootstrap/` | State storage account, resource group `rg-learning`, Azure roles for the Terraform identity | `tfstate-bootstrap` / `bootstrap.tfstate` | none — **run locally** |
| `.` | Shared Basic ACR (`eastus2`), build identity + its federated credential + `sc-learning-build` | `tfstate` / `learning.tfstate` | `terraform-infra` |

The Terraform identity can read and write the `tfstate` container only, and can only grant roles inside the resource
groups bootstrap creates for it. Bootstrap's own state is reachable by the admin group only.

All global resources live in **eastus2**.

- **`infra` changes** go through a PR to `main`: `terraform-infra` runs **Plan**, waits for approval on the
  `terraform-infra` environment, then **Apply**s the saved plan. *Pipelines → Environments* shows when it was last
  applied.
- **`bootstrap` changes** are applied locally by a member of `sg-learning-terraform-admins`, after the change is
  merged to `main` (see *Changing bootstrap*). Its state is still remote and locked, so only one person can apply at a
  time.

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
| Environment | `terraform-infra` | `pipelines/terraform-infra.yml` |
| Pipeline | `terraform-infra` (folder `\infra`) | — |
| Pipeline | `api-build-push` (folder `\app`) | — |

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

2. **Environment** — *Pipelines → Environments → New environment* → name **`terraform-infra`**, Resource *None*.
   Then *⋮ → Approvals and checks → + → Approvals*:
   - Approvers: **`[Learning]\Project Administrators`** (contains `sg-learning-terraform-admins`)
   - Instructions: *Review the Plan stage output before approving.*
   - Timeout: 1 day
   - *Advanced:* tick **Allow approvers to approve their own runs**. This is a solo learning repo; untick it once
     there are separate reviewers.

3. **Pipeline** — *Pipelines → New pipeline → Azure Repos Git → Learning → Existing Azure Pipelines YAML file* →
   `/pipelines/terraform-infra.yml` → **Save** (from the *Run* dropdown, not Run). Then *⋮ → Rename/move* → name
   **`terraform-infra`**, folder **`\infra`**.

4. **Run** it. The first run asks you to **Permit** the service connection and the environment.
   Approve the Apply once you've reviewed the plan. This creates the ACR, the build identity, its federated credential
   and the `sc-learning-build` service connection.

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

## One-off: separate bootstrap state and scope the Terraform identity (2026-10)

Existing setups only; a fresh setup from step 1 already ends up like this. It moves bootstrap's state into its own
`tfstate-bootstrap` container, moves `rg-learning` from `infra` to bootstrap, and narrows the Terraform identity's
roles to the `tfstate` container and `rg-learning`. Merge the change to `main` first, then from an up-to-date `main`:

```sh
export ARM_SUBSCRIPTION_ID=$(az account show --query id -o tsv)

# 1. Delete the container_name line from backend.hcl (see backend.hcl.example).

# 2. Bootstrap, still on its old state location: adopt rg-learning, create the new container, re-scope the roles
cd infra/bootstrap
terraform init -reconfigure -backend-config=../backend.hcl -backend-config="container_name=tfstate"
MSYS_NO_PATHCONV=1 terraform import azurerm_resource_group.shared \
  "/subscriptions/$ARM_SUBSCRIPTION_ID/resourceGroups/rg-learning"
terraform plan    # import done; adds the container; replaces terraform_rbac_admin and terraform_state
terraform apply -target=azurerm_resource_group.shared -target=azurerm_storage_container.bootstrap \
  -target=azurerm_role_assignment.terraform_rbac_admin

# The old terraform_state assignment sits on the locked storage account, so the lock blocks its delete
# (409 ScopeLocked). Remove the lock, replace only that assignment, then a full apply recreates the lock.
account=$(terraform output -raw storage_account_name)
az lock delete --name lock-learning-tfstate --resource-group rg-learning-tfstate \
  --resource-name "$account" --resource-type Microsoft.Storage/storageAccounts
terraform apply -target=azurerm_role_assignment.terraform_state
terraform apply   # recreates the lock

# 3. Move bootstrap's state into the new container
terraform init -migrate-state -backend-config=../backend.hcl
terraform plan    # must say: No changes

# 4. Delete the old copy (and its versions) so nothing reads it by mistake. Soft delete keeps it 30 more days,
#    unreadable unless undeleted.
az storage blob delete --auth-mode login --account-name "$account" -c tfstate -n bootstrap.tfstate
for v in $(az storage blob list --auth-mode login --account-name "$account" -c tfstate \
    --prefix bootstrap.tfstate --include v --query "[].versionId" -o tsv); do
  # az storage blob delete has no --version-id, so call the Blob REST API directly.
  az rest --method delete --resource https://storage.azure.com --headers x-ms-version=2021-08-06 \
    --url "https://$account.blob.core.windows.net/tfstate/bootstrap.tfstate?versionid=$v"
done
```

5. Run `terraform-infra` (merging already triggers it). The Plan must show only `azurerm_resource_group.this` being
   **removed from state** (not destroyed) and no other changes. Approve it. The `removed` block in `main.tf` can be
   deleted in a later change.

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

Re-run the `terraform-infra` pipeline afterwards so the environment history reflects the current state.
