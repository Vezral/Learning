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
    random = {
      source  = "hashicorp/random"
      version = "~> 3.6"
    }
  }

  # Remaining settings come from backend.hcl: terraform init -backend-config=../backend.hcl
  backend "azurerm" {
    container_name   = "tfstate"
    key              = "learning.tfstate"
    use_azuread_auth = true
  }
}
