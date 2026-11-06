---
paths:
  - "**/README.md"
---

# README files

- **Terse: what to do, not why.** Steps, commands, names to type and the errors a reader will hit. A sentence of
  context only where a step makes no sense without it.
- **No design decisions or rationale** (why a tool, region, identity or pattern was chosen, what was tried): those
  live in `CLAUDE.md`, `.claude/rules/` and `docs/tasks/`. No facts the reader doesn't act on.
- **Don't repeat across READMEs**: link instead (the root README links to `infra/README.md` for Azure setup).
