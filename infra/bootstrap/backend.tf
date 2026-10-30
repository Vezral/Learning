# Bootstrap stores its state in the storage account it creates. The very first run uses a gitignored
# backend_override.tf (backend "local") and is then migrated here — see ../README.md.
# Its own container, so the Terraform pipeline identity (tfstate container only) can't read or change it.
# Remaining settings come from ../backend.hcl, which must not set container_name (it would override this one).
terraform {
  backend "azurerm" {
    container_name   = "tfstate-bootstrap"
    key              = "bootstrap.tfstate"
    use_azuread_auth = true
  }
}
