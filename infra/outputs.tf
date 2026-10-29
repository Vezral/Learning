# Copy acr_name into pipelines/vars/shared.yml (see README.md).

output "acr_name" {
  value = azurerm_container_registry.this.name
}

output "acr_login_server" {
  value = azurerm_container_registry.this.login_server
}

output "build_service_connection_name" {
  value = azuredevops_serviceendpoint_azurerm.build.service_endpoint_name
}
