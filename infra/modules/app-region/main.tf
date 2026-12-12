# The API in one region of one environment, in the region's shared Container Apps environment
# (infra/container-apps.tf). The image is deployed by the api-deploy pipeline; Terraform only sets the first one.

# Name ≤ 32 characters, hence the short region code.
resource "azurerm_container_app" "api" {
  name                         = "ca-${var.prefix}-api-${var.env}-${var.location_short}"
  resource_group_name          = var.resource_group.name
  container_app_environment_id = var.container_app_environment.id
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

      # Read by the API as ConnectionStrings:Database.
      env {
        name  = "ConnectionStrings__Database"
        value = var.database_connection_string
      }

      # Read by the API's AddServiceBusClient as the ServiceBus section: the app identity, no key.
      env {
        name  = "ServiceBus__fullyQualifiedNamespace"
        value = var.service_bus_namespace
      }

      env {
        name  = "ServiceBus__credential"
        value = "managedidentity"
      }

      env {
        name  = "ServiceBus__clientId"
        value = var.identity_client_id
      }

      env {
        name  = "HeartbeatQueue"
        value = var.heartbeat_queue
      }
    }
  }

  # api-deploy owns the image tag after the first apply.
  lifecycle {
    ignore_changes = [template[0].container[0].image]

    # The app runs in the environment's region; keep its resource group in the same one.
    precondition {
      condition     = var.container_app_environment.location == var.resource_group.location
      error_message = "The Container Apps environment and the app's resource group must be in the same region."
    }
  }
}
