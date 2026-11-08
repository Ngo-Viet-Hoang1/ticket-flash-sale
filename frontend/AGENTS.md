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
- **API & Server State:** Use `api` / `baseClient` from `@/shared/api` and TanStack Query (`QueryProvider`), split consistently into `api/{domain}Api.ts` (HTTP), `api/{domain}Queries.ts` (keys & queries), and `api/{domain}Mutations.ts` (mutations). Derive all backend DTO/enum types from generated `@/shared/api/schema` (`pnpm --prefix frontend run api:generate`) instead of hand-writing duplicate interfaces. Set `meta: { suppressToast: true }` on `useMutation` whenever callers handle errors with contextual `toast.error(...)` (prevents duplicate global `MutationCache` toasts). Avoid raw `fetch()` calls, speculative writes on mount, or piling domain DTOs into `src/shared/types/index.ts`.
- **Styling & Theme:** Use semantic Tailwind CSS tokens defined in `src/app/globals.css` (`bg-background`, `bg-card`, `text-foreground`, `text-muted-foreground`, `border-border`) and primitives in `@/shared/ui/`. Avoid hardcoded colors (`bg-white`, `bg-zinc-*`, `text-slate-*`) that break dark/light theme parity.
- **Next.js 16 `<Activity>` & URL Sub-View Sync:** Because `cacheComponents: true` preserves client component state across route transitions, derive shareable sub-view state (e.g., `?section=`) from `useSearchParams()` and update client-only URL params via `window.history.pushState` (new sub-view) / `replaceState` (closing/switching) instead of `router.push` to avoid `_rsc` round-trip flicker while keeping browser Back working.
- **Offline-Safe Media Assets:** Store static storefront and seed images locally under `frontend/public/images/` instead of external Unsplash hotlinks so UI renders reliably offline.
- **Time-Sensitive UI (Countdowns):** Anchor countdown timers to backend-provided `serverTime` (clock-skew offset) and trigger a single-fire `onZero` invalidation keyed by `targetIso` when backend reads evaluate expiration at 0ms lag; reserve randomized jitter and capped retries strictly for endpoints awaiting async server transitions.
- **Card Links & Infinite Lists:** Inside repeated catalog cards, render a single `<Link>` on the primary heading using the Stretched Link pattern (`relative` on `<article>`, `after:absolute after:inset-0` on `<Link>`) instead of duplicating `<Link>` across date/image/title/CTA. Use `prefetch={false}` on long/infinite lists and omit active links when an item is non-navigable.
- **Prop-Safe Transient State:** Avoid boolean error/loaded flags (`useState(false)` for `imgError`) that become stale when props change or Next.js `<Activity>` reuses a mounted component. Track the failing value (`failedSrc === src`) or reset via `key={src}`.
- **Frontend State Boundaries (4 Buckets):** Keep server data in **TanStack Query**, bookmarkable/shareable filter & navigation state in **URL `searchParams`** (via a lean hook deriving valid values from a single source of truth — do NOT mirror URL filters in Zustand), cross-component client UI state in **Zustand**, and ephemeral local state in `useState`.
- **Input & Clean Code Hygiene:** Avoid pairing `<input type="search">` with a custom clear (`×`) button without disabling native cancel icons — prefer `type="text"` with `inputMode="search"` so browsers never render double `×` icons. Derive filter option/validation lists from one source of truth and remove unused exports/hooks before staging.
- **AHA & Flat Readability:** Keep control flow linear with early `if` returns instead of nested ternaries. Only extract lookup tables or `cva` when there are 3+ variants or styling shared in 2+ places (keep related fields in one cohesive map rather than parallel tables); inline 1–2-case conditions at the point of use.
- **Minimal Props & Self-Contained Actions:** Pass only needed primitive props to internal/leaf components (reserve whole domain objects for feature containers reading many fields). Do not thread callbacks, derived maps, or modal `open`/`onOpenChange` states through parent components — encapsulate `<DialogTrigger asChild>` state inside the dialog component, call `useQueryClient().invalidateQueries(...)` where actions live, and place cross-feature formatters/hooks in `src/shared/lib/formatters.ts` or `src/shared/hooks/` (never cross-import another feature's `utils/`).
- **Non-Occluding & Truthful Interactive UI:** On desktop, place control/cart sidebars beside interactive maps or grids rather than floating overlays that cover rows. Render geometry/seats faithfully to DB data (avoid fake aisles or blind name-only switchers when the map is 1 click away), rely on focus-refetch/`409` invalidation or real-time streams instead of redundant manual "Refresh Seats" buttons, prefer inline lazy-loaded accordions (single rotating icon + concise label) over cross-page query-param banners when viewing child items, and reuse installed `@/shared/ui/` primitives (`Dialog`, `Tabs`) before writing custom toggle state.
- **Verification (Tiered):** For small/iterative edits, run `pnpm --prefix frontend run typecheck` and `eslint` on modified files. Run full `pnpm --prefix frontend run lint` and `pnpm --prefix frontend run build` when changing App Router files (`page.tsx`/`layout.tsx`), Server/Client boundaries, `next.config.ts`, Cache Components/PPR, or when finishing a Task / preparing to commit.

