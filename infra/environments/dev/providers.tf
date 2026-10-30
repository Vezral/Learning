# Same sign-in as ../../providers.tf: az CLI + AZDO_PERSONAL_ACCESS_TOKEN locally, OIDC through sc-<prefix>-terraform
# in the pipeline. One subscription, so every environment is applied by the same Terraform identity (CLAUDE.md).
# The shared stack (../../container-apps.tf) creates the Container Apps environments and registers their providers.
provider "azurerm" {
  features {}

  resource_provider_registrations = "none"
  resource_providers_to_register  = ["Microsoft.App", "Microsoft.ManagedIdentity"]
}

provider "azuredevops" {
  org_service_url = var.ado_org_url
}
