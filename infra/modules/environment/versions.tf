terraform {
  required_providers {
    azurerm = {
      source = "hashicorp/azurerm"
    }
    azuredevops = {
      source = "microsoft/azuredevops"
    }
    azapi = {
      source = "azure/azapi"
    }
    random = {
      source = "hashicorp/random"
    }
  }
}
