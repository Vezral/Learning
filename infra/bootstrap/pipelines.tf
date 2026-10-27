# Pipeline for the infra stack and the environment that gates its Apply stage.
# Bootstrap itself has no pipeline: it is run locally by a member of sg-<prefix>-terraform-admins.

data "azuredevops_git_repository" "this" {
  project_id = data.azuredevops_project.this.id
  name       = var.ado_repo_name
}

resource "azuredevops_environment" "infra" {
  project_id  = data.azuredevops_project.this.id
  name        = "terraform-infra"
  description = "Apply history for the infra Terraform stack. Managed by Terraform."
}

resource "azuredevops_check_approval" "infra" {
  project_id           = data.azuredevops_project.this.id
  target_resource_type = "environment"
  target_resource_id   = azuredevops_environment.infra.id
  # sg-<prefix>-terraform-admins is added to Project Administrators click-ops. The Terraform identity is also a
  # member but cannot approve: approvals are interactive.
  approvers    = [data.azuredevops_group.project_admins.origin_id]
  instructions = "Review the Plan stage output before approving."
  # Solo learning repo: whoever pushed must be able to approve. Set false once there are separate reviewers.
  requester_can_approve = true
  timeout               = 1440
}

resource "azuredevops_build_definition" "infra" {
  project_id = data.azuredevops_project.this.id
  name       = "terraform-infra"
  path       = "\\infra"

  ci_trigger {
    use_yaml = true
  }

  repository {
    repo_type   = "TfsGit"
    repo_id     = data.azuredevops_git_repository.this.id
    branch_name = "refs/heads/main"
    yml_path    = "pipelines/terraform-infra.yml"
  }

  variable {
    name  = "backendResourceGroup"
    value = azurerm_resource_group.tfstate.name
  }

  variable {
    name  = "backendStorageAccount"
    value = azurerm_storage_account.tfstate.name
  }

  variable {
    name  = "backendContainer"
    value = azurerm_storage_container.tfstate.name
  }

  variable {
    name  = "terraformServiceConnectionId"
    value = data.azuredevops_serviceendpoint_azurerm.terraform.id
  }
}

resource "azuredevops_pipeline_authorization" "infra_endpoint" {
  project_id  = data.azuredevops_project.this.id
  resource_id = data.azuredevops_serviceendpoint_azurerm.terraform.id
  type        = "endpoint"
  pipeline_id = azuredevops_build_definition.infra.id
}

resource "azuredevops_pipeline_authorization" "infra_environment" {
  project_id  = data.azuredevops_project.this.id
  resource_id = azuredevops_environment.infra.id
  type        = "environment"
  pipeline_id = azuredevops_build_definition.infra.id
}
