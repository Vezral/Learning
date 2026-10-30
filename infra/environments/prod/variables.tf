variable "acr_name" {
  description = "Name of the shared ACR. The pipeline passes acrName from pipelines/vars/shared.yml as TF_VAR_acr_name."
  type        = string
}

variable "ado_org_url" {
  description = "Azure DevOps organization URL."
  type        = string
  default     = "https://dev.azure.com/kimseangtancs"
}
