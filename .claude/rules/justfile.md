---
paths:
  - "justfile"
---

# justfile

Routine local commands, run with `just <recipe>`; `just` alone lists them by group.

- **Name a recipe `<target>-<action>`, where the target is the main thing it acts on, and put it in that target's
  group** (`[group('<target>')]`): `db-export-dev-data` acts on the database, so it's in `db`.
  - `docker`: the whole local stack through Docker Compose (`docker-up`, `docker-down`, `docker-logs`,
    `docker-reset-db`), even when one app is the point (`docker-reset-db` deletes the database volume, but restarts
    every app).
  - `db`: the database or its data, outside Compose (`db-export-dev-data`).
  - `<app>`: a function app run with Core Tools (`heartbeat-start`).
  - A new target (e.g. `api`, `infra`) gets its own prefix and group; keep recipes of a group together in the file.
- **The action is a verb, then what it acts on** if the target alone doesn't say it (`export-dev-data`, `reset-db`).
- **Each recipe has a comment** (`just --list` shows it) and only plain commands, so it runs in PowerShell (the
  `windows-shell`) and Git Bash alike: no shell-specific syntax.
- **A recipe wraps a command a reader could run by hand**; the README shows the recipe. A renamed or new recipe is
  updated everywhere it's mentioned (`README.md`, `.claude/rules/`, messages that name it, e.g. the Migrations
  app's).
