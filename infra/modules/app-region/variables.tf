variable "prefix" {
  description = "Short lowercase alphanumeric name used in resource names."
  type        = string
}

variable "env" {
  description = "Environment name, e.g. dev or prod."
  type        = string
}

variable "resource_group" {
  description = "Regional resource group for this environment and region."
  type = object({
    name     = string
    location = string
  })
}

variable "container_app_environment" {
  description = "The region's shared Container Apps environment (infra/container-apps.tf)."
  type = object({
    id       = string
    location = string
  })
}

variable "location_short" {
  description = "Short region code used in names with a length limit, e.g. eus2."
  type        = string
}

variable "identity_id" {
  description = "ID of the user-assigned identity the app runs as and pulls images with."
  type        = string
}

variable "identity_client_id" {
  description = "Client ID of that identity, for clients that sign in with it (Service Bus)."
  type        = string
}

variable "acr_login_server" {
  description = "Login server of the shared ACR."
  type        = string
}

variable "min_replicas" {
  description = "Minimum replicas; 0 scales to zero when idle."
  type        = number
}

variable "max_replicas" {
  description = "Maximum replicas."
  type        = number
}

variable "database_connection_string" {
  description = "ADO.NET connection string of the environment's database, signed in as the app identity. No secret."
  type        = string
}

variable "service_bus_namespace" {
  description = "Fully qualified name of the environment's Service Bus namespace (<name>.servicebus.windows.net)."
  type        = string
}

variable "heartbeat_queue" {
  description = "Name of the queue the API sends heartbeat requests to."
  type        = string
}
