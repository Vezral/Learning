# Azure permissions for the identity the Terraform pipelines run as.
# The identity itself (app registration + federated credential + Contributor on the subscription) and the
# sc-<prefix>-terraform service connection are created click-ops by the Azure DevOps service connection wizard —
# see ../README.md.

data "azurerm_subscription" "current" {}

# Roles Terraform may never grant. Everything else is allowed, so infra can grant new roles without a bootstrap change.
locals {
  denied_roles = [
    # Privileged administrator roles: could grant more than the Terraform identity has.
    "Owner",
    "Contributor",
    "User Access Administrator",
    "Role Based Access Control Administrator",
    # Could reach the state store, including bootstrap's own state (data roles, or account keys).
    "Storage Blob Data Owner",
    "Storage Blob Data Contributor",
    "Storage Blob Data Reader",
    "Storage Account Contributor",
    "Storage Account Key Operator Service Role",
    "Reader and Data Access",
  ]

  # role_definition_id is the full /providers/.../roleDefinitions/<guid> path; conditions need the bare GUID.
  denied_role_ids = join(", ", [for r in data.azurerm_role_definition.denied : basename(r.role_definition_id)])
}

data "azurerm_role_definition" "denied" {
  for_each = toset(local.denied_roles)

  name = each.value
}

# Least privilege instead of Owner: may create/delete assignments of any role except those above. Subscription scope,
# because infra creates the resource groups it manages.
resource "azurerm_role_assignment" "terraform_rbac_admin" {
  scope                = data.azurerm_subscription.current.id
  role_definition_name = "Role Based Access Control Administrator"
  principal_id         = var.terraform_principal_object_id
  principal_type       = "ServicePrincipal"
  condition_version    = "2.0"
  condition            = <<-EOT
    (
     (
      !(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})
     )
     OR
     (
      @Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAllValues:GuidNotEquals {${local.denied_role_ids}}
     )
    )
    AND
    (
     (
      !(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'})
     )
     OR
     (
      @Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAllValues:GuidNotEquals {${local.denied_role_ids}}
     )
    )
  EOT
}

# The tfstate container only, not the account: bootstrap's own state is out of reach.
resource "azurerm_role_assignment" "terraform_state" {
  scope                = azurerm_storage_container.tfstate.id
  role_definition_name = "Storage Blob Data Contributor"
  principal_id         = var.terraform_principal_object_id
  principal_type       = "ServicePrincipal"
}
