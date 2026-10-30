# The API in one region of one environment: logs, a consumption-only Container Apps environment and the app.
# The image is deployed by the api-deploy pipeline; Terraform only sets the first one.

resource "azurerm_log_analytics_workspace" "this" {
  name                = "log-${var.prefix}-${var.env}-${var.location_short}"
  resource_group_name = var.resource_group.name
  location            = var.resource_group.location
  sku                 = "PerGB2018"
  retention_in_days   = 30
}

resource "azurerm_container_app_environment" "this" {
  name                       = "cae-${var.prefix}-${var.env}-${var.location_short}"
  resource_group_name        = var.resource_group.name
  location                   = var.resource_group.location
  logs_destination           = "log-analytics"
  log_analytics_workspace_id = azurerm_log_analytics_workspace.this.id
}

# Name ≤ 32 characters, hence the short region code.
resource "azurerm_container_app" "api" {
  name                         = "ca-${var.prefix}-api-${var.env}-${var.location_short}"
  resource_group_name          = var.resource_group.name
  container_app_environment_id = azurerm_container_app_environment.this.id
  revision_mode                = "Single"

  # Pulls from the shared ACR with this identity (AcrPull), no registry password.
  identity {
    type         = "UserAssigned"
    identity_ids = [var.identity_id]
  }

  registry {
    server   = var.acr_login_server
    identity = var.identity_id
  }

  ingress {
    external_enabled = true
    target_port      = 8080

    traffic_weight {
      latest_revision = true
      percentage      = 100
    }
  }

  template {
    min_replicas = var.min_replicas
    max_replicas = var.max_replicas

    container {
      name   = "api"
      image  = "${var.acr_login_server}/api:latest"
      cpu    = 0.25
      memory = "0.5Gi"
    }
  }

  # api-deploy owns the image tag after the first apply.
  lifecycle {
    ignore_changes = [template[0].container[0].image]
  }
}
