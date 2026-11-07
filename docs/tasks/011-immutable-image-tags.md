# 011: Immutable image tags

- **Started:** 2026-11-07
- **Status:** done (2026-11-07)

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
- **No new role**: `AcrPush` (classic "RBAC Registry Permissions" mode, which this registry uses) covers managing
  tags, including the lock; confirmed by the first run.
- Rejected: a different tag scheme (`name:` with the commit SHA or `$(Build.BuildId)`, unique per pipeline but not
  readable); ABAC repository permissions mode (would replace `AcrPull`/`AcrPush` everywhere for no gain here).

## Steps

- [x] Check + lock in `pipelines/api-build-push.yml`.
- [x] `.claude/rules/pipelines.md`, `infra/README.md` (check the lock); remove from `backlog.md`.
- [x] Push; the next `api-build-push` run proves `AcrPush` can lock.
- [x] Lock the existing date tags once by hand (`az acr repository update … --write-enabled false
  --delete-enabled false` per tag, as the admin group).

## Verification

- Run `20261107.1` built, pushed and locked both images (the build identity, `AcrPush` only), then deployed:
  `az acr repository show-tags --detail` shows `20261107.1` with `writeEnabled`/`deleteEnabled` `false` in `api` and
  `api-migrations`, `latest` still `true`.
- Older tags (`api` 20261030.2 – 20261106.1, `api-migrations` 20261104.1 – 20261106.1) locked by hand; afterwards
  only `latest` is unlocked in either repository.
- Tested by hand: **Rerun stage** on `20261107.1` logged "already pushed from this commit; locking it" for both images
  and rebuilt nothing. A second pipeline on the same YAML (counter from `.1`) built `20261107.2`; its next run,
  `20261107.3`, against an `api:20261107.3` imported from `20261106.1` (commit `4847e79`), failed with "already
  exists from commit 4847e79…" before building, leaving that tag unchanged and pushing no `api-migrations:20261107.3`.
  The test tag was removed with `az acr repository untag` (the manifest is shared with the locked `20261106.1`).

## Notes

- `az acr repository show --image <repo>:<tag>` exits non-zero when the tag doesn't exist; that's the existence check.
- `--write-enabled false` alone already blocks deletes; `--delete-enabled false` makes the lock explicit. A future
  cleanup (`acr purge`) skips locked tags unless given `--include-locked`.
