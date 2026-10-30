# Subscription comes from ARM_SUBSCRIPTION_ID. Locally the providers sign in with az CLI and AZDO_PERSONAL_ACCESS_TOKEN;
# in the pipeline both use OIDC through the sc-<prefix>-terraform service connection (ARM_USE_OIDC etc.).
provider "azurerm" {
  features {}

  # Register only what this stack uses, not the provider's default list of dozens.
  resource_provider_registrations = "none"
  resource_providers_to_register = [
    "Microsoft.App",
    "Microsoft.ContainerRegistry",
    "Microsoft.ManagedIdentity",
    "Microsoft.OperationalInsights",
  ]
}

provider "azuredevops" {
  org_service_url = var.ado_org_url
}
