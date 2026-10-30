resource "random_string" "suffix" {
  length  = 6
  special = false
  upper   = false
}

# Created by bootstrap, which scopes the Terraform identity's role-assignment rights to it.
data "azurerm_resource_group" "this" {
  name = "rg-${var.prefix}"
}

# The resource group moved to bootstrap; forget it here without deleting it. Can be removed once applied.
removed {
  from = azurerm_resource_group.this

  lifecycle {
    destroy = false
  }
}

# Single registry shared by all environments and regions. Without replicas, workloads in other regions pull
# cross-region from eastus2. Set replica_locations (and acr_sku = "Premium") to geo-replicate instead.
resource "azurerm_container_registry" "this" {
  name                    = "acr${var.prefix}${random_string.suffix.result}"
  resource_group_name     = data.azurerm_resource_group.this.name
  location                = data.azurerm_resource_group.this.location
  sku                     = var.acr_sku
  admin_enabled           = false
  zone_redundancy_enabled = var.acr_sku == "Premium"

  dynamic "georeplications" {
    for_each = toset(var.replica_locations)

    content {
      location                = georeplications.value
      zone_redundancy_enabled = true
    }
  }
}

# Identity the app pipeline pushes images as, via workload identity federation (no secrets).
resource "azurerm_user_assigned_identity" "build" {
  name                = "id-${var.prefix}-build"
  resource_group_name = data.azurerm_resource_group.this.name
  location            = data.azurerm_resource_group.this.location
}

# Trusts tokens Azure DevOps issues for the sc-<prefix>-build service connection (devops.tf).
resource "azurerm_federated_identity_credential" "build" {
  name                      = "ado-sc-${var.prefix}-build"
  user_assigned_identity_id = azurerm_user_assigned_identity.build.id
  audience                  = ["api://AzureADTokenExchange"]
  issuer                    = azuredevops_serviceendpoint_azurerm.build.workload_identity_federation_issuer
  subject                   = azuredevops_serviceendpoint_azurerm.build.workload_identity_federation_subject
}

resource "azurerm_role_assignment" "acr_push" {
  scope                = azurerm_container_registry.this.id
  role_definition_name = "AcrPush"
  principal_id         = azurerm_user_assigned_identity.build.principal_id
}

# `az acr login --name` resolves the registry through ARM, which needs read access.
resource "azurerm_role_assignment" "acr_reader" {
  scope                = azurerm_container_registry.this.id
  role_definition_name = "Reader"
  principal_id         = azurerm_user_assigned_identity.build.principal_id
}
