# Azure permissions for the identity the Terraform pipelines run as.
# The identity itself (app registration + federated credential + Contributor on the subscription) and the
# sc-<prefix>-terraform service connection are created click-ops by the Azure DevOps service connection wizard —
# see ../README.md.

locals {
  # Built-in roles Terraform may grant: AcrPush, Reader. Add a role here only when infra needs it.
  assignable_role_ids = "8311e382-0749-4cb8-b61a-304f252e45ec, acdd72a7-3385-48ef-bd42-f606fba81ae7"
}

# Least privilege instead of Owner: may only create/delete assignments of the roles above, and only inside the
# resource groups it manages, so it can't grant anything on the state store.
resource "azurerm_role_assignment" "terraform_rbac_admin" {
  scope                = azurerm_resource_group.shared.id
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
      @Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {${local.assignable_role_ids}}
     )
    )
    AND
    (
     (
      !(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'})
     )
     OR
     (
      @Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {${local.assignable_role_ids}}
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
