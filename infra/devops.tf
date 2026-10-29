# Service connection for the build identity (pushes images to the ACR). It is the Azure DevOps half of the identity's
# federated credential (main.tf), so both are created in one apply. Pipelines, environments and approvals stay click-ops (README.md);
# api-build-push is permitted to use this connection on its first run.

data "azurerm_client_config" "current" {}

data "azurerm_subscription" "current" {}

data "azuredevops_project" "this" {
  name = var.ado_project_name
}

# Name must match `buildServiceConnection` in pipelines/vars/shared.yml.
resource "azuredevops_serviceendpoint_azurerm" "build" {
  project_id                             = data.azuredevops_project.this.id
  service_endpoint_name                  = "sc-${var.prefix}-build"
  description                            = "Managed by Terraform"
  service_endpoint_authentication_scheme = "WorkloadIdentityFederation"
  azurerm_spn_tenantid                   = data.azurerm_client_config.current.tenant_id
  azurerm_subscription_id                = data.azurerm_subscription.current.subscription_id
  azurerm_subscription_name              = data.azurerm_subscription.current.display_name

  credentials {
    serviceprincipalid = azurerm_user_assigned_identity.build.client_id
  }
}
