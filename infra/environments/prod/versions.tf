terraform {
  required_version = ">= 1.9"

  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = "~> 4.0"
    }
    azuredevops = {
      source  = "microsoft/azuredevops"
      version = "~> 1.0"
    }
    azapi = {
      source  = "azure/azapi"
      version = "~> 2.0"
    }
    random = {
      source  = "hashicorp/random"
      version = "~> 3.0"
    }
  }

  # Remaining settings come from backend.hcl: terraform init -backend-config=../../backend.hcl
  backend "azurerm" {
    container_name   = "tfstate"
    key              = "learning-prod.tfstate"
    use_azuread_auth = true
  }
}
