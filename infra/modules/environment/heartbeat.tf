# The heartbeat function (src/Functions/Heartbeat): a Flex Consumption function app that writes one row to the
# database every day. Its own identity, host storage and Application Insights, all without keys. Runs in the first app
# region; heartbeat-build-deploy deploys the code.

locals {
  heartbeat_location = var.locations[0]
  heartbeat_short    = local.location_short[local.heartbeat_location]
  # Vended by bootstrap, so the Terraform identity may grant Storage Blob Data Owner in it (heartbeat_storage below).
  heartbeat_resource_group = data.azurerm_resource_group.this[local.heartbeat_location]
}

# Identity the function runs as: host storage, deployment package, telemetry and its database user
# (Migrations/Permissions/0002_HeartbeatUser.sql).
resource "azurerm_user_assigned_identity" "heartbeat" {
  name                = "id-${var.prefix}-heartbeat-${var.env}"
  resource_group_name = azurerm_resource_group.global.name
  location            = azurerm_resource_group.global.location
}

# Account names are global DNS names (≤ 24 lowercase letters and digits), hence the random suffix.
resource "random_string" "heartbeat_suffix" {
  length  = 6
  special = false
  upper   = false
}

# The host's timer lock and schedule record, and the deployment package. Entra ID only (the provider's
# storage_use_azuread).
resource "azurerm_storage_account" "heartbeat" {
  name                            = "st${var.prefix}hb${var.env}${random_string.heartbeat_suffix.result}"
  resource_group_name             = local.heartbeat_resource_group.name
  location                        = local.heartbeat_resource_group.location
  account_tier                    = "Standard"
  account_replication_type        = "LRS"
  min_tls_version                 = "TLS1_2"
  shared_access_key_enabled       = false
  allow_nested_items_to_be_public = false
}

# Flex Consumption runs the app from the zip a deployment uploads here.
resource "azurerm_storage_container" "heartbeat_package" {
  name                  = "app-package"
  storage_account_id    = azurerm_storage_account.heartbeat.id
  container_access_type = "private"
}

# Blob leases (the timer's singleton lock) need Owner, not Contributor.
resource "azurerm_role_assignment" "heartbeat_storage" {
  scope                = azurerm_storage_account.heartbeat.id
  role_definition_name = "Storage Blob Data Owner"
  principal_id         = azurerm_user_assigned_identity.heartbeat.principal_id
}

# The region's shared workspace (infra/container-apps.tf).
data "azurerm_log_analytics_workspace" "shared" {
  name                = "log-${var.prefix}-${local.heartbeat_short}"
  resource_group_name = "rg-${var.prefix}-${local.heartbeat_location}"
}

# Entra ID ingestion only: the connection string alone can't send telemetry.
resource "azurerm_application_insights" "heartbeat" {
  name                         = "appi-${var.prefix}-heartbeat-${var.env}-${local.heartbeat_short}"
  resource_group_name          = local.heartbeat_resource_group.name
  location                     = local.heartbeat_resource_group.location
  workspace_id                 = data.azurerm_log_analytics_workspace.shared.id
  application_type             = "web"
  local_authentication_enabled = false
}

resource "azurerm_role_assignment" "heartbeat_telemetry" {
  scope                = azurerm_application_insights.heartbeat.id
  role_definition_name = "Monitoring Metrics Publisher"
  principal_id         = azurerm_user_assigned_identity.heartbeat.principal_id
}

resource "azurerm_service_plan" "heartbeat" {
  name                = "asp-${var.prefix}-heartbeat-${var.env}-${local.heartbeat_short}"
  resource_group_name = local.heartbeat_resource_group.name
  location            = local.heartbeat_resource_group.location
  os_type             = "Linux"
  sku_name            = "FC1"
}

locals {
  # No secrets: each client ID picks the managed identity that signs in.
  heartbeat_app_settings = {
    AzureWebJobsStorage__accountName          = azurerm_storage_account.heartbeat.name
    AzureWebJobsStorage__credential           = "managedidentity"
    AzureWebJobsStorage__clientId             = azurerm_user_assigned_identity.heartbeat.client_id
    APPLICATIONINSIGHTS_CONNECTION_STRING     = azurerm_application_insights.heartbeat.connection_string
    APPLICATIONINSIGHTS_AUTHENTICATION_STRING = "Authorization=AAD;ClientId=${azurerm_user_assigned_identity.heartbeat.client_id}"
    # The worker's Azure Monitor exporter (Program.cs) signs in with this identity.
    AZURE_CLIENT_ID             = azurerm_user_assigned_identity.heartbeat.client_id
    ConnectionStrings__Database = "${local.database_connection};User Id=${azurerm_user_assigned_identity.heartbeat.client_id}"
    # 01:00 UTC = 09:00 UTC+08:00. Always UTC: Linux plans ignore WEBSITE_TIME_ZONE.
    HeartbeatSchedule = "0 0 1 * * *"
    # The Service Bus trigger's connection (Connection = "ServiceBus"), signed in as this identity (service-bus.tf).
    ServiceBus__fullyQualifiedNamespace = local.service_bus_namespace
    ServiceBus__credential              = "managedidentity"
    ServiceBus__clientId                = azurerm_user_assigned_identity.heartbeat.client_id
    HeartbeatQueue                      = azurerm_servicebus_queue.heartbeats.name
  }
}

# azapi, not azurerm_function_app_flex_consumption: azurerm (4.81, still in 5.x) always adds an AzureWebJobsStorage
# connection string with an empty key, which the host prefers over the identity settings, so it can't reach storage.
# The app settings below are the complete list.
resource "azapi_resource" "heartbeat" {
  type      = "Microsoft.Web/sites@2024-04-01"
  name      = "func-${var.prefix}-heartbeat-${var.env}-${local.heartbeat_short}"
  parent_id = local.heartbeat_resource_group.id
  location  = local.heartbeat_resource_group.location

  identity {
    type         = "UserAssigned"
    identity_ids = [azurerm_user_assigned_identity.heartbeat.id]
  }

  # The portal's link to Application Insights (Monitor, Invocations); it adds this tag itself if it's missing.
  tags = {
    "hidden-link: /app-insights-resource-id" = azurerm_application_insights.heartbeat.id
  }

  body = {
    kind = "functionapp,linux"
    properties = {
      # In the casing Azure returns: azapi compares strings exactly, so azurerm's "serverFarms" is a change every plan.
      serverFarmId = replace(azurerm_service_plan.heartbeat.id, "serverFarms", "serverfarms")
      httpsOnly    = true
      functionAppConfig = {
        # Flex Consumption runs the zip a deployment uploads here, read with the app's identity.
        deployment = {
          storage = {
            type  = "blobContainer"
            value = "${azurerm_storage_account.heartbeat.primary_blob_endpoint}${azurerm_storage_container.heartbeat_package.name}"
            authentication = {
              type                           = "UserAssignedIdentity"
              userAssignedIdentityResourceId = azurerm_user_assigned_identity.heartbeat.id
            }
          }
        }
        runtime = {
          name    = "dotnet-isolated"
          version = "10.0"
        }
        scaleAndConcurrency = {
          instanceMemoryMB     = 512
          maximumInstanceCount = 1
        }
      }
      siteConfig = {
        minTlsVersion = "1.2"
        appSettings   = [for name, value in local.heartbeat_app_settings : { name = name, value = value }]
        # The portal's Code + Test calls the admin endpoint from the browser; the master key still guards it.
        cors = {
          allowedOrigins = ["https://portal.azure.com"]
        }
      }
    }
  }

  # The host can't start without its storage; the Service Bus trigger can't listen without its role.
  depends_on = [azurerm_role_assignment.heartbeat_storage, azurerm_role_assignment.heartbeat_heartbeats_receiver]
}

# Deployments sign in with Entra ID (sc-<prefix>-deploy-<env>), never a publishing password.
resource "azapi_update_resource" "heartbeat_basic_auth" {
  for_each = toset(["scm", "ftp"])

  type      = "Microsoft.Web/sites/basicPublishingCredentialsPolicies@2024-04-01"
  name      = each.value
  parent_id = azapi_resource.heartbeat.id

  body = {
    properties = {
      allow = false
    }
  }
}

# heartbeat-build-deploy uploads the package as this environment's deploy identity: on this app only.
resource "azurerm_role_assignment" "deploy_heartbeat" {
  scope                = azapi_resource.heartbeat.id
  role_definition_name = "Website Contributor"
  principal_id         = azurerm_user_assigned_identity.deploy.principal_id
}
