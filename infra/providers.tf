# Subscription comes from ARM_SUBSCRIPTION_ID. Locally the provider signs in with az CLI; in the pipeline it uses OIDC
# through the sc-<prefix>-terraform service connection (ARM_USE_OIDC etc.).
provider "azurerm" {
  features {}

  # Register only what this stack uses, not the provider's default list of dozens.
  resource_provider_registrations = "none"
  resource_providers_to_register  = ["Microsoft.ContainerRegistry", "Microsoft.ManagedIdentity"]
}
