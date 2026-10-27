# Azure permissions for the identity the Terraform pipelines run as.
# The identity itself (app registration + federated credential + Contributor on the subscription) and the
# sc-<prefix>-terraform service connection are created click-ops by the Azure DevOps service connection wizard,
# as are its Azure DevOps org membership and Project Administrators role — see ../README.md.

data "azurerm_subscription" "current" {}

data "azuredevops_project" "this" {
  name = var.ado_project_name
}

data "azuredevops_serviceendpoint_azurerm" "terraform" {
  project_id            = data.azuredevops_project.this.id
  service_endpoint_name = "sc-${var.prefix}-terraform"
}

data "azuredevops_group" "project_admins" {
  project_id = data.azuredevops_project.this.id
  name       = "Project Administrators"
}

locals {
  # Built-in roles Terraform may grant: AcrPush, Reader, Storage Blob Data Contributor.
  assignable_role_ids = "8311e382-0749-4cb8-b61a-304f252e45ec, acdd72a7-3385-48ef-bd42-f606fba81ae7, ba92f5b4-2d11-453d-a403-e96b0029c9fe"
}

# Least privilege instead of Owner: may only create/delete assignments of the roles above.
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

resource "azurerm_role_assignment" "terraform_state" {
  scope                = azurerm_storage_account.tfstate.id
  role_definition_name = "Storage Blob Data Contributor"
  principal_id         = var.terraform_principal_object_id
  principal_type       = "ServicePrincipal"
}
