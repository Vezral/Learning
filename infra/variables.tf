variable "primary_location" {
  description = "Primary region for global resources (resource group, ACR home, identities)."
  type        = string
  default     = "eastus2"
}

variable "replica_locations" {
  description = "Additional regions the ACR is geo-replicated to (requires Premium). Empty: other regions pull cross-region."
  type        = list(string)
  default     = []

  validation {
    condition     = !contains(var.replica_locations, var.primary_location)
    error_message = "replica_locations must not include primary_location."
  }
}

variable "prefix" {
  description = "Short lowercase alphanumeric name used in resource names."
  type        = string
  default     = "learning"
}

variable "acr_sku" {
  description = "Container registry SKU: Basic, Standard or Premium. Geo-replication requires Premium."
  type        = string
  default     = "Basic"

  validation {
    condition     = var.acr_sku == "Premium" || length(var.replica_locations) == 0
    error_message = "Geo-replication (replica_locations) requires acr_sku = \"Premium\"."
  }
}

variable "ado_org_url" {
  description = "Azure DevOps organization URL."
  type        = string
  default     = "https://dev.azure.com/kimseangtancs"
}

variable "ado_project_name" {
  description = "Azure DevOps project that hosts the repo and pipeline."
  type        = string
  default     = "Learning"
}

variable "ado_repo_name" {
  description = "Azure Repos Git repository containing the pipeline YAML."
  type        = string
  default     = "Learning"
}
