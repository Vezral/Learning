# 005: Restructure CLAUDE.md and the READMEs

- **Started:** 2026-11-06
- **Status:** done (2026-11-06)

## Goal

Keep the root CLAUDE.md under ~100 lines: what every session needs at the root, area details only when working in
that area, and task history only when starting or continuing a task. Make the READMEs instructions only.

## Decisions

- **Path-scoped rules in `.claude/rules/`** (`paths:` frontmatter) instead of nested CLAUDE.md files: globs can span
  folders (`**/*.cs` covers `Api/` and `Migrations/`), and the files stay out of the Docker build context and the
  `api-build-push` path trigger. Nested CLAUDE.md files were tried first and replaced.
- **Task files in `docs/tasks/`**, numbered like Spec Kit (`NNN-<slug>.md`), plus `backlog.md` for future work.
  Not rules: nothing loads them automatically; CLAUDE.md says when to read them.
- **Rules hold what is true now; plans go in the backlog** (the network plan moved out of `terraform.md`, deferred
  pipeline ideas out of `pipelines.md`).
- **READMEs are terse** (`.claude/rules/readme.md`): what to do, not why. Rationale lives in CLAUDE.md, the rules
  and the task files.
- **Root `README.md`** for prerequisites and local development (moved from `infra/README.md`); `infra/README.md`
  covers only Azure and Azure DevOps.
- **`.env.template`** committed (`!.env.template` in `.gitignore`); `.env` stays gitignored.

## Steps

- [x] Root CLAUDE.md down to ~70 lines; gotchas reduced to the two still relevant
- [x] `.claude/rules/`: `terraform.md`, `pipelines.md`, `csharp.md`, `api.md`, `migrations.md`, `readme.md`
- [x] `docs/tasks/`: README with the template, tasks 001–005 from history, `backlog.md`
- [x] Root `README.md` (prerequisites, local development) and `.env.template`
- [x] `infra/README.md` trimmed to instructions; facts only it held moved to the rules; broken multi-line commands
  fixed
- [x] Commit

## Verification

The rules load when matching files are read or edited (seen for `pipelines.md`, `terraform.md` and `readme.md`).
All references to moved sections (`compose.yaml`, `compose.debug.yaml`, `backlog.md`, `infra/README.md`) point to
their new location. `docker compose config` validates; the winget package IDs in the README exist.
