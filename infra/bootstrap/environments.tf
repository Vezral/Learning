# Resource-group vending: the regional resource groups of every environment (rg-<prefix>-<env>-<region>), created here
# so the Terraform identity can be given rights scoped to them. The environment stacks look them up and fill them.

locals {
  # "<env>-<region>" => { env, location }
  environment_regions = {
    for pair in setproduct(var.environments, var.app_locations) : "${pair[0]}-${pair[1]}" => {
      env      = pair[0]
      location = pair[1]
    }
  }

  # Roles the Terraform identity may grant inside a vended resource group, on top of what terraform_rbac_admin allows
  # everywhere: the storage data roles an app needs on its own storage (e.g. Functions host storage). The state store
  # is in rg-<prefix>-tfstate, outside every such scope.
  vended_roles = ["Storage Blob Data Owner"]

  vended_role_ids = join(", ", [for r in data.azurerm_role_definition.vended : basename(r.role_definition_id)])
}

data "azurerm_role_definition" "vended" {
  for_each = toset(local.vended_roles)

  name = each.value
}

# Holds only that region's resources of that environment. The provider refuses to delete a group that still contains
# resources, so removing an entry from the lists fails until the environment stack has emptied it.
resource "azurerm_resource_group" "environment" {
  for_each = local.environment_regions

  name     = "rg-${var.prefix}-${each.value.env}-${each.value.location}"
  location = each.value.location
}

# Additive to terraform_rbac_admin (terraform-identity.tf): in this group only, may also create and delete assignments
# of vended_roles.
resource "azurerm_role_assignment" "terraform_vended_roles" {
  for_each = azurerm_resource_group.environment

  scope                = each.value.id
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
      @Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {${local.vended_role_ids}}
     )
    )
    AND
    (
     (
      !(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'})
     )
     OR
     (
      @Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {${local.vended_role_ids}}
     )
    )
  EOT
}
