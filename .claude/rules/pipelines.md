---
paths:
  - "pipelines/**"
---

# Azure Pipelines (`pipelines/`)

Azure Pipelines YAML; paths below are relative to `pipelines/`. Each file is named after its Azure DevOps pipeline.
The pipelines, environments, approvals and `sc-learning-terraform` are registered by hand (`infra/README.md`); they
are not in Terraform because whatever applies them could edit prod's approvals.

## Pipelines

- `terraform-infra.yml` — Plan → approval → Apply for `infra` (`shared`), then dev, then prod
  (`templates/terraform.yml`, approval environments `terraform-infra`, `terraform-infra-<env>`). A stack is planned
  only after the previous one was applied or had no changes.
- `api-build-push.yml` — runs every test (`dotnet test`, results on the run's *Tests* tab), then builds and pushes
  `api` and `api-migrations` (`:<YYYYMMDD>.<n>` + `latest`) to the shared ACR when image inputs or tests change on
  `main` (include-list path trigger: add any new input). The tag is the run's default build number
  (`$(Build.BuildNumber)`, no `name:` override). **Tags are immutable**: each one is locked in ACR after its push
  (`az acr repository update --write-enabled false --delete-enabled false`; `latest` stays writable). If the tag
  already exists from another commit (the `<n>` counter restarts when the pipeline is recreated), the run fails before
  building: queue runs until `<n>` passes the existing tags, or run the next day. A re-run of the same commit skips
  the build and only re-applies the lock. Deleting an old tag means unlocking it first
  (`--write-enabled true --delete-enabled true`).
- `api-deploy.yml` — triggered by `api-build-push`: per environment, a `Migrate` job sets `api-migrations:<tag>` on the
  migration job, starts it and polls it to `Succeeded`; then each region runs `az containerapp update` and a `/tasks`
  smoke test against the new revision (`templates/app-deploy.yml`). Dev, then prod after approval on
  `app-prod-eastus2` (a later region is deployed `after` eastus2, without its own approval). A manual run with an
  older build rolls the app back; migrations only go forward.
- `heartbeat-build-deploy.yml` — on `main` changes to the heartbeat function or its test inputs: runs
  `Heartbeat.IntegrationTests`, `dotnet publish` → `heartbeat.zip` artifact, then per environment (dev, then prod
  after approval on `app-prod-eastus2`) `az functionapp deployment source config-zip` and waits until the host lists
  its functions (`templates/function-deploy.yml`, generic per function app). `api-build-push` excludes
  `src/Functions` and the heartbeat tests from its trigger but still runs them. The schema the function needs ships
  with `api-deploy`'s migrations.

## Values

- Values from Azure (state store, ACR name, service connection names and IDs) live in committed **variable
  templates**: `vars/shared.yml`, and `vars/dev.yml` / `prod.yml` (prefixed with the env name, since all are included
  at pipeline level). Copied by hand from `terraform output` or the portal. Unlike variable groups they exist at
  compile time (`${{ variables.x }}`), so they can set `azureSubscription` and `environment`.
- Variable groups are for secrets only (none today).

## Gotchas

- **Create an Azure DevOps environment and its approval before the first run that uses it.** A deployment job
  auto-creates a missing environment *without* checks, so the first Apply would run unapproved.
- **Don't use `succeeded()` in a stage condition after a stage that may be skipped**: for stages it checks the whole
  upstream graph, so a skipped `Apply_shared` also skipped dev and prod. Check `dependencies.<stage>.result`.
- **Image labels aren't shown in the ACR portal** (config blob, not manifest):
  `docker buildx imagetools inspect <acr>.azurecr.io/api:<tag> --format '{{json .Image.Config.Labels}}'`.