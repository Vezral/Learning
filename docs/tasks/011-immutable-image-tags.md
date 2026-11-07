# 011: Immutable image tags

- **Started:** 2026-11-07
- **Status:** in progress

## Goal

`api-build-push` never replaces an existing `<YYYYMMDD>.<n>` tag in ACR. Deploys and rollbacks rely on a tag always
meaning the same commit; today `docker push` silently overwrites it if the run counter restarts (the pipeline is
recreated), so a tag running in prod could change without the prod approval.

## Decisions

- **Lock each tag in ACR after its push** (`az acr repository update --write-enabled false --delete-enabled false`):
  the registry itself refuses a later overwrite or delete, whoever pushes. Works on Basic. `latest` stays writable.
- **Check before building** for a clear failure: if the tag exists, read its `org.opencontainers.image.revision`
  label (`docker buildx imagetools inspect`). Another commit → fail with what to do. Same commit (a re-run, e.g. after
  the lock step failed) → skip the build and re-apply the lock, so the step is idempotent.
- **No new role expected**: the docs say `AcrPush` (classic "RBAC Registry Permissions" mode, which this registry
  uses) covers managing tags. Unverified until the first run; if the lock is refused, the image is already pushed and
  a re-run only retries the lock.
- Rejected: a different tag scheme (`name:` with the commit SHA or `$(Build.BuildId)`, unique per pipeline but not
  readable); ABAC repository permissions mode (would replace `AcrPull`/`AcrPush` everywhere for no gain here).

## Steps

- [x] Check + lock in `pipelines/api-build-push.yml`.
- [x] `.claude/rules/pipelines.md`, `infra/README.md` (check the lock); remove from `backlog.md`.
- [ ] Push; the next `api-build-push` run proves `AcrPush` can lock (or add the missing permission in `infra/main.tf`).
- [ ] Lock the existing date tags once by hand (`az acr repository update … --write-enabled false
  --delete-enabled false` per tag, as the admin group).

## Verification

<!-- How it was proven to work. -->

## Notes

- `az acr repository show --image <repo>:<tag>` exits non-zero when the tag doesn't exist; that's the existence check.
