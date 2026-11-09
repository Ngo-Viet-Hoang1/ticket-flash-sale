---
name: phase-ship
description: >-
  Orchestrate end-to-end implementation, TDD verification, cross-model adversarial
  review via swarm, and generate a vertical-slice Commit Playbook from an approved
  spec in docs/specs/. Use when the user says "Triển khai ...", "Ship ...", or
  asks to implement an approved spec.
---

# Phase / Flow Ship Skill (Token-Efficient Orchestration + Commit Playbook)

Execute an approved spec in `docs/specs/<slug>.md` end-to-end while minimizing token waste, enforcing `tdd-and-review`, and concluding with a ready-to-review vertical-slice Commit Playbook.

## Procedure

### 1. Pre-Flight Check
- Locate and read the target spec in `docs/specs/`. If no approved spec exists, stop and instruct the user to finalize it with `phase-spec` first.
- Read `.agents/skills/tdd-and-review/SKILL.md` and apply its requirements (or pass them into worker briefs if using `/swarm`).

### 2. Token-Efficient Execution Topology (Choose Smallest Fit)
- **Small / Single-Layer Tasks (< 15 files, refactors, UX fixes, single-module backend):**
  - **Do NOT use `/swarm`.** Implement, test, and self-review directly in the current session so context is reused without repeating `AGENTS.md` and codebase reads across extra agents.
- **Medium Scoped Refactors / Cleanups (5–25 files, clear plan):**
  - Prefer `invoke_subagent` with `Model: "flash"` workers (one for backend, one for frontend) over `/swarm`, then perform a strict Two-Axis Review (`tdd-and-review`) and `-c Release` verification in the coordinator.
- **Multi-Layer Full-Stack Specs (Backend + Frontend truly independent):**
  - Call `swarm(action="models", all=true)` and pick fast, cost-efficient coding models for implementers (`implementer`, `fe-implementer` — each writes its own unit tests) and a strong cross-model `reviewer` (Claude Sonnet/Opus first, falling back to Neon High on quota limits).
  - Only spawn a separate `tdd-qa` worker when the spec introduces heavy concurrency/race-condition Integration tests; otherwise let `implementer` write and verify them directly.
  - Keep `workspace: "inherit"` and **NEVER** run concurrent `dotnet build`/`dotnet test` commands (always use `-c Release`).

### 3. Fast Loop vs. Final Verification Gate
- **OpenAPI Sync Rule (when backend API contracts change):** Build `TicketFlashSale.API` in `-c Release`; if `http://localhost:5038` already serves an older running process, temporarily run the newly built Release DLL on an ephemeral port (e.g., `5099`), run `openapi-typescript`, and kill the temporary process immediately before syncing frontend types.
- **During implementation/fix loops:** Run fast targeted checks only (`dotnet test backend/tests/TicketFlashSale.UnitTests --filter <Feature> -c Release --no-restore` and `pnpm --prefix frontend run typecheck` + `eslint` on touched files). Do NOT re-run the full Testcontainers suite on every minor edit.
- **Review & Fix Loop:** Run 1 read-only Two-Axis Review (`tdd-and-review`). Route any `Blocker`/`Major` findings back once, then re-verify.
- **Final Verification Gate (run ONCE after the final edit):**
  - Backend: `UnitTests`, `ArchitectureTests`, and `IntegrationTests` (`-c Release`).
  - Frontend (if touched): `pnpm --prefix frontend run typecheck`, `lint`, and `build`.
  - Kill all completed swarm workers (`swarm(action="kill")`) before writing the final hand-off.

### 4. Automatic Commit Playbook (STRICTLY READ-ONLY GIT)
- **NEVER** execute `git add`, `git commit`, `git stage`, or destructive git commands.
- **Pre-Commit Flow Summary:** Before emitting the Commit Playbook, provide a concise 10–15 line execution flow summary mapping how requests traverse the touched files so the developer can verify comprehension and spot bloat before committing.
- Run read-only `git log -n 3 --format="%h %ai %s"` and `git status --short`.
- Group all changed/new files belonging to this spec into small, coherent **vertical commit slices** (easiest/lowest-risk slices first; exclude unrelated pre-existing working-tree files).
- Assign **chronological timestamps continuing after the latest commit date** (spaced naturally across days) with Angular conventional commit messages.
- Output for each slice:
  1. 1–2 sentence diff summary so the user can review quickly.
  2. Exact list of files in the slice.
  3. Copy-pasteable PowerShell block (`git add ...`, `$env:GIT_AUTHOR_DATE=...`, `$env:GIT_COMMITTER_DATE=...`, `git commit -m "..."`) for the user to run after reviewing `git diff`.
