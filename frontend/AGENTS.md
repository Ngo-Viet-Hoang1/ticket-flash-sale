<!-- BEGIN:nextjs-agent-rules -->

## This is NOT the Next.js you know

This version has breaking changes — APIs, conventions, and file structure may all differ from your training data. Read the relevant guide in `node_modules/next/dist/docs/` (resolved from this file's directory; in monorepos the `next` package may not be visible from the repo root) before writing any code. Heed deprecation notices.

This block is written and re-added by `next dev` — verify at `node_modules/next/dist/server/lib/generate-agent-files.js`. Removing it from a diff only re-creates the uncommitted change; committing it with your work keeps the tree clean.

<!-- END:nextjs-agent-rules -->

# Frontend Conventions (`frontend/`)

Follow root [AGENTS.md](../AGENTS.md) rules (Simplicity First, Surgical Changes, Closed Scope, Git Safety).

## Structure (`src/`)

Lightweight 4-part App Router layout (**no full 6-layer FSD** such as `entities/` or `widgets/`):

- `src/app/` — Routing only (`page.tsx`, `layout.tsx`, `loading.tsx`, `error.tsx`, route groups). Keep route files thin; delegate interactive client logic to features.
- `src/features/<domain>/` — Vertical feature slices added as domain features are built (`auth`, `events`, `reservations`, `orders`, `tickets`): API queries/mutations, Zod schemas, hooks, and feature UI components.
- `src/components/` — Global app-shell components (`Header.tsx`, `ThemeToggle.tsx`, footer/navigation).
- `src/shared/` — Cross-cutting infrastructure (`api/`, `lib/`, `providers/`, `stores/`, `ui/` primitives).

## Rules

- **Scope Discipline:** Only create routes, pages, or components explicitly requested for the current task/sprint. Do not scaffold speculative future pages or mock routes ahead of scope.
- **API & Server State:** Use `api` / `baseClient` from `@/shared/api` and TanStack Query (`QueryProvider`). Avoid raw `fetch()` calls for backend APIs and avoid piling new domain DTOs into `src/shared/types/index.ts` (keep auth-core types minimal there; scope domain types inside `src/features/<domain>/` or generated `@/shared/api/schema`).
- **Styling & Theme:** Use semantic Tailwind CSS tokens defined in `src/app/globals.css` (`bg-background`, `bg-card`, `text-foreground`, `text-muted-foreground`, `border-border`) and primitives in `@/shared/ui/`. Avoid hardcoded colors (`bg-white`, `bg-zinc-*`, `text-slate-*`) that break dark/light theme parity.
- **Verification:** Run `pnpm --prefix frontend run lint` and `pnpm --prefix frontend run build` (or `pnpm run lint` / `pnpm run build` inside `frontend/`) after frontend changes.

