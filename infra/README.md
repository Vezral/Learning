# Infrastructure

| Stack | Contains | State key | Pipeline |
| --- | --- | --- | --- |
| `bootstrap/` | State storage account, Azure roles for the Terraform identity, `terraform-infra` environment, approval and pipeline | `bootstrap.tfstate` | none — **run locally** |
| `.` | Shared Basic ACR (`eastus2`), push identity + `sc-learning-acr`, `api-build-push` pipeline | `learning.tfstate` | `terraform-infra` |

All global resources live in **eastus2**.

- **`infra` changes** go through a PR to `main`: `terraform-infra` runs **Plan**, waits for approval on the
  `terraform-infra` environment, then **Apply**s the saved plan. *Pipelines → Environments* shows when it was last
  applied.
- **`bootstrap` changes** are applied locally by a member of `sg-learning-terraform-admins`, after the change is
  merged to `main` (see *Changing bootstrap*). Its state is still remote and locked, so only one person can apply at a
  time.

Highest-level identities and groups (the admin group, the Terraform identity and their Azure DevOps memberships) are
**click-ops by design**, and bootstrap only references them by object ID or name. Restricted identities, such as the ACR
push identity, are created by the `infra` stack (see `CLAUDE.md`).

The ACR is Basic (cheapest tier, no geo-replication). Workloads outside eastus2 pull cross-region. To geo-replicate
later, set `acr_sku = "Premium"` and `replica_locations` in `variables.tf`.

## Click-ops (one-off, before the first bootstrap)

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
   - Name: **`sc-learning-terraform`** (must match exactly — Terraform looks it up by name)
   - **Leave "Grant access permission to all pipelines" unchecked** (Terraform authorizes the two pipelines).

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
     group **Project Administrators**.
   - **Group rules → Add group rule** → `sg-learning-terraform-admins` → Access level **Basic** → project **Learning**
     → group **Project Administrators**.

4. Put both object IDs in `bootstrap/bootstrap.auto.tfvars`, then `az logout && az login` so your token includes the
   new group membership.

## Local prerequisites

```sh
export ARM_SUBSCRIPTION_ID=$(az account show --query id -o tsv)
read -rs AZDO_PERSONAL_ACCESS_TOKEN && export AZDO_PERSONAL_ACCESS_TOKEN
```

PAT scopes: Build (read & execute), Code (read), Project and Team (read), Service Connections (read & query),
Graph (read), Environment (read & manage).

## First-time setup

```sh
# 1. Bootstrap with local state (the storage account doesn't exist yet)
cd infra/bootstrap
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

# 3. Commit and push to main. terraform-infra runs → approve its Apply in Azure DevOps.
#    That creates the ACR and api-build-push; run api-build-push once manually.
```

Check the result:

```sh
az acr show --name <acr-name> --query "{sku:sku.name, location:location}" -o table   # Basic, eastus2
az acr repository show-tags --name <acr-name> --repository api
```

## Changing bootstrap

Bootstrap has no pipeline: it holds the state store and the Terraform identity's own permissions, so it is applied
by a person, not by the identity it configures. Merge the change to `main` first, then from an up-to-date `main`
with the local prerequisites above:

```sh
cd infra/bootstrap
terraform init -backend-config=../backend.hcl
terraform plan
terraform apply
```

## Break-glass for infra (local run)

If `terraform-infra` can't run (e.g. a broken service connection), apply `infra` locally the same way:

```sh
cd infra
terraform init -backend-config=backend.hcl
terraform plan
terraform apply
```

Re-run the `terraform-infra` pipeline afterwards so the environment history reflects the current state.
