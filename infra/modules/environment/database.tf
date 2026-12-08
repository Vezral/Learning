# The environment's database (Azure SQL Database, free offer, Entra-only) and the Container Apps job that migrates it.
# The database lives in one region (database_location) and every region's app connects to it; a second region would
# add a failover-group secondary. The job runs in the first app region's Container Apps environment.

locals {
  database_short = local.location_short[var.database_location]

  # The database's regional resource group: the app's in that region, or its own if no app runs there (centralus
  # today: eastus2 can't host Azure SQL on this subscription).
  # Name and location only: a resource and a data source don't share one object type.
  database_resource_group = one(concat(
    [for rg in azurerm_resource_group.database : { name = rg.name, location = rg.location }],
    [for location, rg in data.azurerm_resource_group.this : { name = rg.name, location = rg.location }
    if location == var.database_location],
  ))

  # Container Apps jobs run in a Container Apps environment, so in an app region.
  migration_location = var.locations[0]
  migration_short    = local.location_short[local.migration_location]

  # No secrets: the client ID picks the managed identity that signs in.
  database_connection = join(";", [
    "Server=tcp:${azurerm_mssql_server.this.fully_qualified_domain_name},1433",
    "Database=${azapi_resource.database.name}",
    "Encrypt=True",
    "Authentication=Active Directory Managed Identity",
  ])
}

resource "azurerm_resource_group" "database" {
  count = contains(var.locations, var.database_location) ? 0 : 1

  name     = "rg-${var.prefix}-${var.env}-${var.database_location}"
  location = var.database_location
}

# Server names are global DNS names, hence the random suffix (like the ACR's).
resource "random_string" "sql_suffix" {
  length  = 6
  special = false
  upper   = false
}

resource "azurerm_mssql_server" "this" {
  name                = "sql-${var.prefix}-${var.env}-${local.database_short}-${random_string.sql_suffix.result}"
  resource_group_name = local.database_resource_group.name
  location            = local.database_resource_group.location
  version             = "12.0"
  minimum_tls_version = "1.2"

  # The migration job's identity is the server's only admin: it applies the schema and creates the app's database
  # user (src/Migrations/). No SQL logins. For break-glass, an admin-group member sets themselves as admin in the portal
  # (infra/README.md); the next apply sets it back.
  azuread_administrator {
    login_username = azurerm_user_assigned_identity.migrate.name
    # For a service principal or managed identity, Azure SQL expects the client (application) ID here.
    object_id                   = azurerm_user_assigned_identity.migrate.client_id
    azuread_authentication_only = true
  }
}

# Container Apps have no fixed outbound IPs. Replace with a private endpoint once the Container Apps environment is
# VNet-integrated; a Microsoft.Sql service endpoint only reaches servers in its own region (docs/tasks/backlog.md).
resource "azurerm_mssql_firewall_rule" "azure_services" {
  name             = "AllowAllWindowsAzureIps"
  server_id        = azurerm_mssql_server.this.id
  start_ip_address = "0.0.0.0"
  end_ip_address   = "0.0.0.0"
}

# azurerm_mssql_database can't use the free offer (useFreeLimit) yet, hence azapi. Serverless; once the month's free
# limit is used up it pauses until the next month instead of billing.
resource "azapi_resource" "database" {
  type      = "Microsoft.Sql/servers/databases@2023-08-01"
  name      = "sqldb-${var.prefix}-${var.env}"
  parent_id = azurerm_mssql_server.this.id
  location  = azurerm_mssql_server.this.location

  body = {
    sku = {
      name     = "GP_S_Gen5"
      tier     = "GeneralPurpose"
      family   = "Gen5"
      capacity = 2
    }
    properties = {
      useFreeLimit                     = true
      freeLimitExhaustionBehavior      = "AutoPause"
      maxSizeBytes                     = 34359738368 # 32 GB, the free offer's maximum
      minCapacity                      = 0.5
      autoPauseDelay                   = 60 # minutes idle before it pauses
      requestedBackupStorageRedundancy = "Local"
      zoneRedundant                    = false
    }
  }

  response_export_values = ["name"]
}

# Identity the migration job runs as. It pulls the api-migrations image and is the SQL server's Entra admin.
resource "azurerm_user_assigned_identity" "migrate" {
  name                = "id-${var.prefix}-migrate-${var.env}"
  resource_group_name = azurerm_resource_group.global.name
  location            = azurerm_resource_group.global.location
}

resource "azurerm_role_assignment" "migrate_acr_pull" {
  scope                = data.azurerm_container_registry.shared.id
  role_definition_name = "AcrPull"
  principal_id         = azurerm_user_assigned_identity.migrate.principal_id
}

# Runs src/Migrations/ against the database. api-deploy sets the image (api-migrations:<tag>) and starts it before each
# release of the app; Terraform only sets a public placeholder, so the first apply doesn't need that image in the ACR.
# Name ≤ 32 characters, hence the short region code. Must match the `migration` region in pipelines/api-deploy.yml.
resource "azurerm_container_app_job" "migrate" {
  name                         = "caj-${var.prefix}-migrate-${var.env}-${local.migration_short}"
  resource_group_name          = data.azurerm_resource_group.this[local.migration_location].name
  location                     = data.azurerm_resource_group.this[local.migration_location].location
  container_app_environment_id = data.azurerm_container_app_environment.shared[local.migration_location].id
  replica_timeout_in_seconds   = 600
  # The migrator already waits for a paused database; a failed script must not be retried blindly.
  replica_retry_limit = 0

  manual_trigger_config {
    parallelism              = 1
    replica_completion_count = 1
  }

  identity {
    type         = "UserAssigned"
    identity_ids = [azurerm_user_assigned_identity.migrate.id]
  }

  registry {
    server   = data.azurerm_container_registry.shared.login_server
    identity = azurerm_user_assigned_identity.migrate.id
  }

  template {
    container {
      name   = "migrations"
      image  = "mcr.microsoft.com/k8se/quickstart-jobs:latest"
      cpu    = 0.25
      memory = "0.5Gi"

      env {
        name  = "ConnectionStrings__Database"
        value = "${local.database_connection};User Id=${azurerm_user_assigned_identity.migrate.client_id}"
      }

      # The app's database user (Migrations/Permissions).
      env {
        name  = "Identities__App__Name"
        value = azurerm_user_assigned_identity.app.name
      }

      env {
        name  = "Identities__App__ClientId"
        value = azurerm_user_assigned_identity.app.client_id
      }

      # The heartbeat function's database user (heartbeat.tf).
      env {
        name  = "Identities__Heartbeat__Name"
        value = azurerm_user_assigned_identity.heartbeat.name
      }

      env {
        name  = "Identities__Heartbeat__ClientId"
        value = azurerm_user_assigned_identity.heartbeat.client_id
      }
    }
  }

  lifecycle {
    ignore_changes = [template[0].container[0].image]
  }

  depends_on = [azurerm_role_assignment.migrate_acr_pull]
}

# api-deploy updates the job's image and starts it as the deploy identity: on this job only.
resource "azurerm_role_assignment" "deploy_migrate_job" {
  scope                = azurerm_container_app_job.migrate.id
  role_definition_name = "Container Apps Jobs Contributor"
  principal_id         = azurerm_user_assigned_identity.deploy.principal_id
}

# Updating the job sends its identity block back, which needs assign rights on the identity.
resource "azurerm_role_assignment" "deploy_migrate_identity" {
  scope                = azurerm_user_assigned_identity.migrate.id
  role_definition_name = "Managed Identity Operator"
  principal_id         = azurerm_user_assigned_identity.deploy.principal_id
}
