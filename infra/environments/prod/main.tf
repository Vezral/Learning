# The prod environment: Container Apps in eastus2 and southeastasia (../../modules/environment).

module "environment" {
  source = "../../modules/environment"

  env      = "prod"
  acr_name = var.acr_name
}
