resource "random_string" "suffix" {
  length  = 6
  special = false
  upper   = false
}

resource "azurerm_resource_group" "this" {
  name     = "rg-${var.prefix}"
  location = var.primary_location
}

# Single registry shared by all environments and regions. Without replicas, workloads in other regions pull
# cross-region from eastus2. Set replica_locations (and acr_sku = "Premium") to geo-replicate instead.
resource "azurerm_container_registry" "this" {
  name                    = "acr${var.prefix}${random_string.suffix.result}"
  resource_group_name     = azurerm_resource_group.this.name
  location                = azurerm_resource_group.this.location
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
resource "azurerm_user_assigned_identity" "acr_push" {
  name                = "id-${var.prefix}-acrpush"
  resource_group_name = azurerm_resource_group.this.name
  location            = azurerm_resource_group.this.location
}

# Trusts tokens Azure DevOps issues for the sc-<prefix>-acr service connection (created by hand, see README.md).
# Skipped until the connection exists and its issuer/subject are in infra.auto.tfvars.
resource "azurerm_federated_identity_credential" "acr_push" {
  count = var.acr_push_federation == null ? 0 : 1

  name                      = "ado-sc-${var.prefix}-acr"
  user_assigned_identity_id = azurerm_user_assigned_identity.acr_push.id
  audience                  = ["api://AzureADTokenExchange"]
  issuer                    = var.acr_push_federation.issuer
  subject                   = var.acr_push_federation.subject
}

resource "azurerm_role_assignment" "acr_push" {
  scope                = azurerm_container_registry.this.id
  role_definition_name = "AcrPush"
  principal_id         = azurerm_user_assigned_identity.acr_push.principal_id
}

# `az acr login --name` resolves the registry through ARM, which needs read access.
resource "azurerm_role_assignment" "acr_reader" {
  scope                = azurerm_container_registry.this.id
  role_definition_name = "Reader"
  principal_id         = azurerm_user_assigned_identity.acr_push.principal_id
}
