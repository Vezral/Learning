# Tasks

One file per piece of work, numbered in the order it was started (`NNN-<slug>.md`, like GitHub Spec Kit), plus
`backlog.md` for work not started yet. Read them when starting or continuing a task; nothing loads them
automatically.

## Starting a task

1. Take the next free number and a short kebab-case slug, e.g. `006-justfile.md`.
2. Copy the template below. If the task comes from `backlog.md`, remove it there.
3. Keep *Steps* up to date as work goes on.

## Finishing a task

1. Set *Status* to `done (<date>)` and fill in *Verification*.
2. Move whatever must stay true into where it is loaded or read: `CLAUDE.md`, `.claude/rules/` or
   `infra/README.md`. A task file is a log: once done, it may go out of date without harm.
3. Copy follow-ups to `backlog.md`.

## Template

```markdown
# NNN: <title>

- **Started:** YYYY-MM-DD
- **Status:** in progress | blocked (<why>) | done (YYYY-MM-DD)

## Goal

## Decisions

<!-- What was chosen and why, including what was tried and dropped. -->

## Steps

- [ ] ...

## Verification

<!-- How it was proven to work. -->

## Notes

<!-- Dead ends, errors and their fixes, follow-ups (copy those to backlog.md). -->
```
