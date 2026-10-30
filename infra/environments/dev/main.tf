# The dev environment: Container Apps in every region of ../../modules/environment (eastus2 for now).

module "environment" {
  source = "../../modules/environment"

  env      = "dev"
  acr_name = var.acr_name
}
