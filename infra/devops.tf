data "azuredevops_project" "this" {
  name = var.ado_project_name
}

data "azuredevops_git_repository" "this" {
  project_id = data.azuredevops_project.this.id
  name       = var.ado_repo_name
}

# Name must match `serviceConnection` in pipelines/app.yml.
resource "azuredevops_serviceendpoint_azurerm" "acr" {
  project_id                             = data.azuredevops_project.this.id
  service_endpoint_name                  = "sc-${var.prefix}-acr"
  description                            = "Managed by Terraform"
  service_endpoint_authentication_scheme = "WorkloadIdentityFederation"
  azurerm_spn_tenantid                   = data.azurerm_client_config.current.tenant_id
  azurerm_subscription_id                = data.azurerm_subscription.current.subscription_id
  azurerm_subscription_name              = data.azurerm_subscription.current.display_name

  credentials {
    serviceprincipalid = azurerm_user_assigned_identity.acr_push.client_id
  }
}

# Trusts tokens Azure DevOps issues for the service connection above.
resource "azurerm_federated_identity_credential" "acr_push" {
  name                      = "ado-sc-${var.prefix}-acr"
  user_assigned_identity_id = azurerm_user_assigned_identity.acr_push.id
  audience                  = ["api://AzureADTokenExchange"]
  issuer                    = azuredevops_serviceendpoint_azurerm.acr.workload_identity_federation_issuer
  subject                   = azuredevops_serviceendpoint_azurerm.acr.workload_identity_federation_subject
}

resource "azuredevops_build_definition" "api" {
  project_id = data.azuredevops_project.this.id
  name       = "api-build-push"
  path       = "\\app"

  ci_trigger {
    use_yaml = true
  }

  repository {
    repo_type   = "TfsGit"
    repo_id     = data.azuredevops_git_repository.this.id
    branch_name = "refs/heads/main"
    yml_path    = "pipelines/app.yml"
  }

  variable {
    name  = "acrName"
    value = azurerm_container_registry.this.name
  }
}

# Pre-authorises the pipeline so its first run doesn't wait for a manual permit.
resource "azuredevops_pipeline_authorization" "acr" {
  project_id  = data.azuredevops_project.this.id
  resource_id = azuredevops_serviceendpoint_azurerm.acr.id
  type        = "endpoint"
  pipeline_id = azuredevops_build_definition.api.id
}
