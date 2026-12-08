# The regional resource groups are vended by ../../bootstrap (environments.tf) since task 012: forget them without
# deleting them. Keep until every state that tracked them has been applied once.
removed {
  from = module.environment.azurerm_resource_group.this

  lifecycle {
    destroy = false
  }
}

# Task 012: the heartbeat app moved from azurerm_function_app_flex_consumption to azapi_resource
# (modules/environment/heartbeat.tf). Adopt it in place; remove both blocks once dev and prod have been applied.
removed {
  from = module.environment.azurerm_function_app_flex_consumption.heartbeat

  lifecycle {
    destroy = false
  }
}

import {
  to = module.environment.azapi_resource.heartbeat
  id = "/subscriptions/0413585d-559a-4a57-8945-d405aa541b1f/resourceGroups/rg-learning-prod-eastus2/providers/Microsoft.Web/sites/func-learning-heartbeat-prod-eus2"
}