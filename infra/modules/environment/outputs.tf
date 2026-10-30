output "fqdns" {
  description = "API host name per region."
  value       = { for location, app in module.app : location => app.fqdn }
}

output "container_app_names" {
  value = { for location, app in module.app : location => app.container_app_name }
}

output "deploy_service_connection_name" {
  value = azuredevops_serviceendpoint_azurerm.deploy.service_endpoint_name
}
