# 008: justfile for routine local commands

- **Started:** 2026-11-07
- **Status:** done (2026-11-07)

## Goal

Short, discoverable commands for the local stack, like npm scripts: `just docker-up`, `docker-down`,
`docker-reset-db`, `docker-logs`.

## Decisions

- **`just`, optional**: the README shows the `just` recipes and says the raw `docker compose` commands are in
  `justfile`. Installed with winget (`Casey.Just`).
- **`windows-shell` is Windows PowerShell**, not `sh`: Git Bash's `sh` is often not on PATH in a PowerShell terminal.
  Recipes stay plain commands that run in both shells.
- **Only the stack's commands**: `dotnet test` and `dotnet format` are already one short command each.
- **Recipes are prefixed `docker-`**, so the name says what they drive (first named `up`, `down`, `db-reset`,
  `logs`).
- `docker-logs` takes the service (default `api`). `just` alone lists the recipes (private `default`).
- `justfile` is in `.dockerignore`, so editing it doesn't invalidate the images' `COPY . .` layer.

## Steps

- [x] `justfile`.
- [x] `README.md` (prerequisites, winget, *Starting the stack*, `.env`), `CLAUDE.md` layout, `.dockerignore`.

## Verification

- `just` lists the four recipes; `just --dry-run docker-reset-db` and `just --dry-run docker-logs migrations` print
  the expected commands.
- `just docker-up` started SQL Server, the migrations and the API (`GET /tasks` → 200); `just docker-down` stopped it
  and kept the `learning_sql-data` volume. `docker-reset-db` not run (it deletes the local database).

## Notes
