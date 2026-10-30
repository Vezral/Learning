# One Container Apps environment per region, shared by dev and prod: the free-trial subscription allows only one
# managed environment per region (and few in total). The apps themselves live in each environment's own resource
# group (infra/environments/<env>). With a subscription per environment, this moves into the environment stacks.

locals {
  # Short codes for names with a length limit; must match infra/modules/environment.
  location_short = {
    eastus2       = "eus2"
    southeastasia = "sea"
  }
}

resource "azurerm_log_analytics_workspace" "apps" {
  for_each = toset(var.app_locations)

  name                = "log-${var.prefix}-${local.location_short[each.value]}"
  resource_group_name = azurerm_resource_group.this.name
  location            = each.value
  sku                 = "PerGB2018"
  retention_in_days   = 30
}

# Name must match the lookup in infra/modules/environment.
resource "azurerm_container_app_environment" "apps" {
  for_each = toset(var.app_locations)

  name                       = "cae-${var.prefix}-${local.location_short[each.value]}"
  resource_group_name        = azurerm_resource_group.this.name
  location                   = each.value
  logs_destination           = "log-analytics"
  log_analytics_workspace_id = azurerm_log_analytics_workspace.apps[each.value].id
}
