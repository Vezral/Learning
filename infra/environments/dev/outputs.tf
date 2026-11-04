output "fqdns" {
  value = module.environment.fqdns
}

output "container_app_names" {
  value = module.environment.container_app_names
}

output "deploy_service_connection_name" {
  value = module.environment.deploy_service_connection_name
}

output "sql_server_fqdn" {
  value = module.environment.sql_server_fqdn
}

output "database_name" {
  value = module.environment.database_name
}

output "migration_job_name" {
  value = module.environment.migration_job_name
}
