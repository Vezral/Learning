# Service Bus: the API (every region) sends to the heartbeats queue, the heartbeat function (heartbeat.tf) receives
# from it and writes a row. The namespace sits with its consumer, in the heartbeat's region. Entra ID only, no keys.

# Basic: queues only, billed per operation with no base charge. Names are global DNS names (6–50 characters).
resource "azurerm_servicebus_namespace" "this" {
  name                = "sbns-${var.prefix}-${var.env}-${local.heartbeat_short}"
  resource_group_name = local.heartbeat_resource_group.name
  location            = local.heartbeat_resource_group.location
  sku                 = "Basic"
  minimum_tls_version = "1.2"
  # No SAS keys or connection strings: every client signs in with its managed identity.
  local_auth_enabled = false
}

# Redelivered up to max_delivery_count times (an exception abandons the message), then dead-lettered.
resource "azurerm_servicebus_queue" "heartbeats" {
  name               = "heartbeats"
  namespace_id       = azurerm_servicebus_namespace.this.id
  max_delivery_count = 10
}

# On the queue only: the API can send to it, and nothing else.
resource "azurerm_role_assignment" "app_heartbeats_sender" {
  scope                = azurerm_servicebus_queue.heartbeats.id
  role_definition_name = "Azure Service Bus Data Sender"
  principal_id         = azurerm_user_assigned_identity.app.principal_id
}

# Receive, complete and abandon messages (the function's Service Bus trigger).
resource "azurerm_role_assignment" "heartbeat_heartbeats_receiver" {
  scope                = azurerm_servicebus_queue.heartbeats.id
  role_definition_name = "Azure Service Bus Data Receiver"
  principal_id         = azurerm_user_assigned_identity.heartbeat.principal_id
}

locals {
  # Both apps read this setting shape: the Functions Service Bus trigger and Microsoft.Extensions.Azure's
  # AddServiceBusClient (the API). Locally, the emulator's connection string takes its place.
  service_bus_namespace = "${azurerm_servicebus_namespace.this.name}.servicebus.windows.net"
}
