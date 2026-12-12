# One environment (dev or prod): a global resource group and one per region, the identities the app runs and deploys
# as, the deploy identity's service connection, the API in every region (app-region) and the database with its
# migration job (database.tf). The apps run in the regions' shared Container Apps environments
# (infra/container-apps.tf).

locals {
  # Short codes for names with a length limit (Container App names ≤ 32 characters); must match
  # infra/container-apps.tf.
  location_short = {
    centralus     = "cus"
    eastus2       = "eus2"
    southeastasia = "sea"
  }
}

data "azurerm_client_config" "current" {}

data "azurerm_subscription" "current" {}

data "azuredevops_project" "this" {
  name = var.ado_project_name
}

data "azurerm_container_registry" "shared" {
  name                = var.acr_name
  resource_group_name = "rg-${var.prefix}"
}

data "azurerm_container_app_environment" "shared" {
  for_each = toset(var.locations)

  name                = "cae-${var.prefix}-${local.location_short[each.value]}"
  resource_group_name = "rg-${var.prefix}-${each.value}"
}

# The environment's global resources (identities). No region suffix: a resource group without one is global.
resource "azurerm_resource_group" "global" {
  name     = "rg-${var.prefix}-${var.env}"
  location = var.primary_location
}

# Vended by infra/bootstrap (environments.tf), which also lets the Terraform identity grant storage data roles in them.
data "azurerm_resource_group" "this" {
  for_each = toset(var.locations)

  name = "rg-${var.prefix}-${var.env}-${each.value}"
}

# Identity every regional app of this environment runs as and pulls images with.
resource "azurerm_user_assigned_identity" "app" {
  name                = "id-${var.prefix}-app-${var.env}"
  resource_group_name = azurerm_resource_group.global.name
  location            = azurerm_resource_group.global.location
}

resource "azurerm_role_assignment" "app_acr_pull" {
  scope                = data.azurerm_container_registry.shared.id
  role_definition_name = "AcrPull"
  principal_id         = azurerm_user_assigned_identity.app.principal_id
}

module "app" {
  source   = "../app-region"
  for_each = data.azurerm_resource_group.this

  prefix                    = var.prefix
  env                       = var.env
  resource_group            = each.value
  container_app_environment = data.azurerm_container_app_environment.shared[each.key]
  location_short            = local.location_short[each.key]
  identity_id               = azurerm_user_assigned_identity.app.id
  identity_client_id        = azurerm_user_assigned_identity.app.client_id
  acr_login_server          = data.azurerm_container_registry.shared.login_server
  # Every region uses the one database (database.tf) as the app identity.
  database_connection_string = "${local.database_connection};User Id=${azurerm_user_assigned_identity.app.client_id}"
  # And sends to the one heartbeats queue (service-bus.tf).
  service_bus_namespace = local.service_bus_namespace
  heartbeat_queue       = azurerm_servicebus_queue.heartbeats.name
  min_replicas          = var.min_replicas
  max_replicas          = var.max_replicas

  # The first revision pulls api:latest; without AcrPull it never becomes ready.
  depends_on = [azurerm_role_assignment.app_acr_pull]
}

# Identity api-deploy rolls out new images as, via workload identity federation (no secrets). It can update this
# environment's Container Apps only.
resource "azurerm_user_assigned_identity" "deploy" {
  name                = "id-${var.prefix}-deploy-${var.env}"
  resource_group_name = azurerm_resource_group.global.name
  location            = azurerm_resource_group.global.location
}

# Trusts tokens Azure DevOps issues for the sc-<prefix>-deploy-<env> service connection.
resource "azurerm_federated_identity_credential" "deploy" {
  name                      = "ado-sc-${var.prefix}-deploy-${var.env}"
  user_assigned_identity_id = azurerm_user_assigned_identity.deploy.id
  audience                  = ["api://AzureADTokenExchange"]
  issuer                    = azuredevops_serviceendpoint_azurerm.deploy.workload_identity_federation_issuer
  subject                   = azuredevops_serviceendpoint_azurerm.deploy.workload_identity_federation_subject
}

resource "azurerm_role_assignment" "deploy_container_apps" {
  for_each = data.azurerm_resource_group.this

  scope                = each.value.id
  role_definition_name = "Container Apps Contributor"
  principal_id         = azurerm_user_assigned_identity.deploy.principal_id
}

# Updating an app also checks join rights on its Container Apps environment, which lives in the shared
# rg-<prefix>-<region>. Apps are not children of the environment, so this grants nothing on the other environment's
# apps.
resource "azurerm_role_assignment" "deploy_container_app_environment" {
  for_each = data.azurerm_container_app_environment.shared

  scope                = each.value.id
  role_definition_name = "Container Apps Contributor"
  principal_id         = azurerm_user_assigned_identity.deploy.principal_id
}

# Updating an app sends its identity block back, which needs assign rights on the identity.
resource "azurerm_role_assignment" "deploy_app_identity" {
  scope                = azurerm_user_assigned_identity.app.id
  role_definition_name = "Managed Identity Operator"
  principal_id         = azurerm_user_assigned_identity.deploy.principal_id
}

# Name must match `<env>DeployServiceConnection` in pipelines/vars/<env>.yml. api-deploy is permitted to use it on
# its first run.
resource "azuredevops_serviceendpoint_azurerm" "deploy" {
  project_id                             = data.azuredevops_project.this.id
  service_endpoint_name                  = "sc-${var.prefix}-deploy-${var.env}"
  description                            = "Managed by Terraform"
  service_endpoint_authentication_scheme = "WorkloadIdentityFederation"
  azurerm_spn_tenantid                   = data.azurerm_client_config.current.tenant_id
  azurerm_subscription_id                = data.azurerm_subscription.current.subscription_id
  azurerm_subscription_name              = data.azurerm_subscription.current.display_name

  credentials {
    serviceprincipalid = azurerm_user_assigned_identity.deploy.client_id
  }
}
