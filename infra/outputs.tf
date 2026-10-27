output "acr_name" {
  value = azurerm_container_registry.this.name
}

output "acr_login_server" {
  value = azurerm_container_registry.this.login_server
}

output "service_connection_name" {
  value = azuredevops_serviceendpoint_azurerm.acr.service_endpoint_name
}

output "pipeline_id" {
  value = azuredevops_build_definition.api.id
}
