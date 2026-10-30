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

variable "app_locations" {
  description = "Regions with a shared Container Apps environment. Must include every region in locations of infra/modules/environment."
  type        = list(string)
  default     = ["eastus2"]

  validation {
    condition     = alltrue([for l in var.app_locations : contains(["eastus2", "southeastasia"], l)])
    error_message = "Add a short code for the new region to local.location_short in container-apps.tf, then to this list."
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
  description = "Azure DevOps project that holds the service connections."
  type        = string
  default     = "Learning"
}
