# Bootstrap is only run locally. Subscription comes from ARM_SUBSCRIPTION_ID; the providers sign in with az CLI and
# AZDO_PERSONAL_ACCESS_TOKEN.
provider "azurerm" {
  features {}

  # Shared keys are disabled on the state account, so data-plane calls must use Entra ID.
  storage_use_azuread = true

  # Register only what this stack uses, not the provider's default list of dozens.
  resource_provider_registrations = "none"
  resource_providers_to_register  = ["Microsoft.Storage"]
}

provider "azuredevops" {
  org_service_url = var.ado_org_url
}
