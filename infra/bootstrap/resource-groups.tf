# Resource groups the Terraform identity manages. They are created here, not in infra, so the identity's
# permissions (terraform-identity.tf) can be scoped to them instead of the subscription.

# Shared resources (ACR, build identity) applied by the infra stack.
resource "azurerm_resource_group" "shared" {
  name     = "rg-${var.prefix}"
  location = var.location

  lifecycle {
    prevent_destroy = true
  }
}
