# Committed on purpose: these must be identical for every run, local or pipeline.
# Changing location force-replaces the state store.
prefix   = "learning"
location = "eastus2"

# Entra group whose members may run Terraform locally (created click-ops, see infra/README.md):
# az ad group show --group sg-learning-terraform-admins --query id -o tsv
admin_group_object_id = "2d9ea571-e663-4f29-9d0d-b4729e4e7633"

# Service principal behind the sc-learning-terraform service connection (created click-ops, see infra/README.md):
# az ad sp show --id <service connection's Service Principal Id> --query id -o tsv
terraform_principal_object_id = "93f0d311-381e-4007-9994-13bcec14278c"
