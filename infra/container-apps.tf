# One Container Apps environment per region, shared by dev and prod: the free-trial subscription allows only one
# managed environment per region (MaxNumberOfRegionalEnvironmentsInSubExceeded). The apps themselves live in each
# environment's own regional resource group (infra/environments/<env>). With a subscription per environment, this
# moves back into the environment stacks (modules/app-region).

locals {
  # Short codes for names with a length limit; must match infra/modules/environment.
  location_short = {
    centralus     = "cus"
    eastus2       = "eus2"
    southeastasia = "sea"
  }
}

# Shared regional resources. The region suffix marks the group as regional (rg-<prefix> is global).
resource "azurerm_resource_group" "region" {
  for_each = toset(var.app_locations)

  name     = "rg-${var.prefix}-${each.value}"
  location = each.value
}

# The environment's logs (dev and prod apps alike): a Container Apps environment has one log destination.
resource "azurerm_log_analytics_workspace" "apps" {
  for_each = azurerm_resource_group.region

  name                = "log-${var.prefix}-${local.location_short[each.key]}"
  resource_group_name = each.value.name
  location            = each.value.location
  sku                 = "PerGB2018"
  retention_in_days   = 30
}

# Name and resource group must match the lookup in infra/modules/environment.
resource "azurerm_container_app_environment" "apps" {
  for_each = azurerm_resource_group.region

  name                       = "cae-${var.prefix}-${local.location_short[each.key]}"
  resource_group_name        = each.value.name
  location                   = each.value.location
  logs_destination           = "log-analytics"
  log_analytics_workspace_id = azurerm_log_analytics_workspace.apps[each.key].id
}
