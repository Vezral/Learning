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
  description = "Region for the environment's global resources (identities)."
  type        = string
  default     = "eastus2"
}

variable "locations" {
  description = "Regions the API runs in. Each needs a short code in main.tf and a shared Container Apps environment (app_locations in infra/variables.tf)."
  type        = list(string)
  # eastus2 only: the free-trial subscription allows one Container Apps environment per region and few in total.
  default = ["eastus2"]

  validation {
    condition     = alltrue([for l in var.locations : contains(["eastus2", "southeastasia"], l)])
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
