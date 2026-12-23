---
name: phase-spec
description: >-
  Use when the user asks to design, interview, or finalize a specification for a
  new phase, stage, flow, or version (e.g., "Chốt spec cho...", "Thiết kế luồng...",
  "Spec cho Stage/Flow/P1b/V1"). Conducts a focused grill-me interview and writes
  a concise spec document in docs/specs/.
---

# Phase / Flow Specification Skill

Turn a phase, flow, or version goal into a single approved contract in `docs/specs/<slug>.md` before writing any production code.

## Scope Sizing & YAGNI Rule

- **1 Spec = 1 Small Stage** (target ≤ 25 production files). Split large multi-stage initiatives into separate specs so each delivery stays cheap to ship and review.
- **Simplicity Cut (YAGNI):** Before finalizing, explicitly challenge every table, endpoint, and UI panel: if it is not required to satisfy core system invariants or the real end-user persona of that screen, cut it to Non-Goals.

## Procedure

1. **Read-Only Context Load**
   - Read `AGENTS.md`, relevant `docs/adr/*.md`, existing `docs/specs/*.md`, and affected code files.
   - Do not re-ask decisions already settled in ADRs or existing code.
   - Verify every referenced symbol, table, and contract directly against current `HEAD` code before reusing text from older specs; when specifying cloud/infra hardware (instance types, vCPU:RAM ratios, pricing), verify current provider specs via web search rather than estimating from memory.

2. **Focused Grill-Me Interview**
   - Surface ONLY unresolved decisions: API contracts, DTO shapes, status/error matrices, concurrency invariants, failure/compensation paths, and simplicity cuts.
   - Present crisp options with a recommended default and explain tradeoffs briefly.
   - Stop and wait for user answers; never resolve ambiguous requirements silently.

3. **Write Minimal Spec (`docs/specs/<slug>.md`)**
   Once decisions are confirmed, write ONE concise Markdown spec containing exactly these sections:
   - **Header Metadata:** Status (`Approved`), Date, Thesis Stage/Version (`V0` / `V1` / `V2` / `Microservice`), Modules & Frontend touched, Related ADRs.
   - **1. Scope & Non-Goals:** Explicit In-Scope and Out-of-Scope items (including deliberate Simplicity Cuts).
   - **2. Schema, Config & API Contracts:** Minimal DB/migration/options diffs, endpoints, DTO fields, and RFC 7807 error matrix (`400`/`403`/`404`/`409`).
   - **3. Execution Flow & Invariants:** Step-by-step flow, transaction/lock ordering, idempotency, and invariants (e.g., `I1: oversell_count = 0`).
   - **4. Module Boundaries:** Explicit `public` vs `internal` surface (`ModuleBoundaryTests` compliance).
   - **5. TDD Verification Matrix:** Concrete Unit, Integration (Testcontainers PostgreSQL 17), Architecture, and Frontend test cases that must fail first and pass after implementation.
   - **6. Vertical Commit Slices:** Ordered list of small, coherent vertical commits (≤ 15 files per slice where practical, low-risk/independent slices first) so `phase-ship` can emit a ready-to-use Commit Playbook.

4. **Approval Gate**
   - Link the created spec file, highlight key tradeoffs or open risks, and wait for the user's approval before implementation.
