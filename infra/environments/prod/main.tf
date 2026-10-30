# The prod environment: Container Apps in every region of ../../modules/environment (eastus2 for now).

module "environment" {
  source = "../../modules/environment"

  env      = "prod"
  acr_name = var.acr_name
}
