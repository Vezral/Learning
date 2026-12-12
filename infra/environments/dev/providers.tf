# Same sign-in as ../../providers.tf: az CLI + AZDO_PERSONAL_ACCESS_TOKEN locally, OIDC through sc-<prefix>-terraform
# in the pipeline. One subscription, so every environment is applied by the same Terraform identity (CLAUDE.md).
provider "azurerm" {
  features {}

  # Shared keys are disabled on the heartbeat's storage account (modules/environment/heartbeat.tf).
  storage_use_azuread = true

  resource_provider_registrations = "none"
  resource_providers_to_register = [
    "Microsoft.App", "Microsoft.Insights", "Microsoft.ManagedIdentity", "Microsoft.ServiceBus", "Microsoft.Sql", "Microsoft.Storage",
    "Microsoft.Web",
  ]
}

# Same sign-in as azurerm (ARM_* environment variables, or az CLI locally). Only for what azurerm can't do yet
# (the SQL free offer, modules/environment/database.tf).
provider "azapi" {}

provider "azuredevops" {
  org_service_url = var.ado_org_url
}
