# Copy these into the sc-<prefix>-acr service connection and the vg-<prefix>-app variable group (see README.md).

output "acr_name" {
  value = azurerm_container_registry.this.name
}

output "acr_login_server" {
  value = azurerm_container_registry.this.login_server
}

output "acr_push_client_id" {
  value = azurerm_user_assigned_identity.acr_push.client_id
}

output "acr_push_tenant_id" {
  value = azurerm_user_assigned_identity.acr_push.tenant_id
}
