# Bootstrap stores its state in the storage account it creates. The very first run uses a gitignored
# backend_override.tf (backend "local") and is then migrated here — see ../README.md.
# Remaining settings come from ../backend.hcl.
terraform {
  backend "azurerm" {
    key              = "bootstrap.tfstate"
    use_azuread_auth = true
  }
}
