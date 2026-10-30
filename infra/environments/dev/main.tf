# The dev environment: Container Apps in eastus2 and southeastasia (../../modules/environment).

module "environment" {
  source = "../../modules/environment"

  env      = "dev"
  acr_name = var.acr_name
}
