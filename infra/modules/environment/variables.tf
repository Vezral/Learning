variable "prefix" {
  description = "Short lowercase alphanumeric name used in resource names."
  type        = string
  default     = "learning"
}

variable "env" {
  description = "Environment name, e.g. dev or prod."
  type        = string
}

variable "primary_location" {
  description = "Region of the environment's global resource group (identities). Need not be in locations."
  type        = string
  default     = "eastus2"
}

variable "locations" {
  description = "Regions the API runs in. Each needs a short code in main.tf."
  type        = list(string)
  # eastus2 only: the free-trial subscription allows few Container Apps environments (one per region).
  default = ["eastus2"]

  validation {
    condition     = alltrue([for l in var.locations : contains(["eastus2", "southeastasia"], l)])
    error_message = "Add a short code for the new region to local.location_short in main.tf, then to this list."
  }
}

variable "database_location" {
  description = "Region of the environment's database. Need not be in locations; each region's app connects to it."
  type        = string
  # Not eastus2: Azure SQL provisioning is restricted there (and in eastus, westus2, …) for the free-trial
  # subscription ("ProvisioningDisabled"). centralus is the nearest allowed region; check others with the Microsoft.Sql
  # capabilities API (infra/README.md, "Database").
  default = "centralus"

  validation {
    condition     = contains(["centralus", "eastus2", "southeastasia"], var.database_location)
    error_message = "Add a short code for the new region to local.location_short in main.tf, then to this list."
  }
}

variable "acr_name" {
  description = "Name of the shared ACR in rg-<prefix> (acrName in pipelines/vars/shared.yml)."
  type        = string
}

variable "min_replicas" {
  description = "Minimum replicas per region; 0 scales to zero when idle."
  type        = number
  default     = 0
}

variable "max_replicas" {
  description = "Maximum replicas per region."
  type        = number
  default     = 2
}

variable "ado_project_name" {
  description = "Azure DevOps project that holds the service connections."
  type        = string
  default     = "Learning"
}
