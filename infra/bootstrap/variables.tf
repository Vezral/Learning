variable "location" {
  description = "Primary region for global resources."
  type        = string
  default     = "eastus2"
}

variable "prefix" {
  description = "Short lowercase alphanumeric name used in resource names."
  type        = string
  default     = "learning"
}

variable "environments" {
  description = "Environments with a stack in ../environments/<env>; each gets a vended resource group per app region."
  type        = list(string)
  default     = ["dev", "prod"]
}

variable "app_locations" {
  description = "Regions the environments' apps run in. Must match locations in ../modules/environment."
  type        = list(string)
  default     = ["eastus2"]
}

variable "admin_group_object_id" {
  description = "Object ID of the Entra admin group (created click-ops) whose members may run Terraform locally (state read/write)."
  type        = string

  validation {
    condition     = can(regex("^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$", var.admin_group_object_id)) && var.admin_group_object_id != "00000000-0000-0000-0000-000000000000"
    error_message = "Set admin_group_object_id in bootstrap.auto.tfvars to the Entra group's object ID (see infra/README.md)."
  }
}

variable "terraform_principal_object_id" {
  description = "Object ID of the service principal behind the sc-<prefix>-terraform service connection (created click-ops)."
  type        = string

  validation {
    condition     = can(regex("^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$", var.terraform_principal_object_id)) && var.terraform_principal_object_id != "00000000-0000-0000-0000-000000000000"
    error_message = "Set terraform_principal_object_id in bootstrap.auto.tfvars to the service principal's object ID (see infra/README.md)."
  }
}
