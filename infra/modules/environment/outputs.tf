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

output "sql_server_fqdn" {
  value = azurerm_mssql_server.this.fully_qualified_domain_name
}

output "database_name" {
  value = azapi_resource.database.name
}

output "migration_job_name" {
  value = azurerm_container_app_job.migrate.name
}

output "heartbeat_function_app_name" {
  value = azapi_resource.heartbeat.name
}

output "heartbeat_resource_group_name" {
  value = local.heartbeat_resource_group.name
}

output "service_bus_namespace_name" {
  value = azurerm_servicebus_namespace.this.name
}
