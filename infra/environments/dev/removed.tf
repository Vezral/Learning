# The regional resource groups are vended by ../../bootstrap (environments.tf) since task 012: forget them without
# deleting them. Keep until every state that tracked them has been applied once.
removed {
  from = module.environment.azurerm_resource_group.this

  lifecycle {
    destroy = false
  }
}
