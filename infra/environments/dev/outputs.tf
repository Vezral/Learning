output "fqdns" {
  value = module.environment.fqdns
}

output "container_app_names" {
  value = module.environment.container_app_names
}

output "deploy_service_connection_name" {
  value = module.environment.deploy_service_connection_name
}
