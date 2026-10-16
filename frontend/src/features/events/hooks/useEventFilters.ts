"use client";

import { useState, useEffect, useCallback, useMemo } from "react";
import { useSearchParams, usePathname } from "next/navigation";
import { useDebounce } from "@/shared/hooks/useDebounce";
import {
  EVENT_CATEGORIES,
  EVENT_SORT_OPTIONS,
  EVENT_STATUS_FILTERS,
} from "../config/eventStatusConfig";
import {
  ALL_CATEGORY,
  ALL_STATUS,
  DEFAULT_SORT,
  EVENT_STATUS,
  type EventCatalogFilter,
  type EventCategory,
  type EventCategoryFilter,
  type EventSortOption,
  type EventStatus,
  type EventsQueryParams,
} from "../types";

const VALID_CATEGORIES = EVENT_CATEGORIES.map((o) => o.value);
const VALID_STATUSES = EVENT_STATUS_FILTERS.map((o) => o.value);
const VALID_SORTS = EVENT_SORT_OPTIONS.map((o) => o.value);

const DEFAULT_FILTERS = {
  search: "",
  status: ALL_STATUS as EventCatalogFilter,
  category: ALL_CATEGORY as EventCategoryFilter,
  sortBy: DEFAULT_SORT as EventSortOption,
  from: undefined as string | undefined,
  to: undefined as string | undefined,
};

type FiltersDraft = typeof DEFAULT_FILTERS;

function parseParam<T extends string>(raw: string | null, valid: readonly T[], fallback: T): T {
  return raw && valid.includes(raw as T) ? (raw as T) : fallback;
}

function readFiltersFromParams(sp: URLSearchParams): FiltersDraft {
  return {
    search: sp.get("search") || "",
    status: parseParam(sp.get("status"), VALID_STATUSES, DEFAULT_FILTERS.status),
    category: parseParam(sp.get("category"), VALID_CATEGORIES, DEFAULT_FILTERS.category),
    sortBy: parseParam(sp.get("sort"), VALID_SORTS, DEFAULT_FILTERS.sortBy),
    from: sp.get("from") || undefined,
    to: sp.get("to") || undefined,
  };
}

export function useEventFilters() {
  const pathname = usePathname();
  const searchParams = useSearchParams();

  // Initialize once from URL params to avoid Next.js RSC round-trips on keystrokes
  const [state, setState] = useState<FiltersDraft>(() => readFiltersFromParams(searchParams));
  const debouncedSearch = useDebounce(state.search, 300);

  // Sync passively to URL without triggering Next.js router navigations
  useEffect(() => {
    if (typeof window === "undefined") return;

    const params = new URLSearchParams();
    if (debouncedSearch.trim()) params.set("search", debouncedSearch.trim());
    if (state.status !== ALL_STATUS) params.set("status", state.status);
    if (state.category !== ALL_CATEGORY) params.set("category", state.category);
    if (state.sortBy !== DEFAULT_SORT) params.set("sort", state.sortBy);
    if (state.from) params.set("from", state.from);
    if (state.to) params.set("to", state.to);

    const qs = params.toString();
    window.history.replaceState(null, "", `${pathname || "/"}${qs ? `?${qs}` : ""}`);
  }, [debouncedSearch, state.status, state.category, state.sortBy, state.from, state.to, pathname]);

  useEffect(() => {
    const handlePopState = () => {
      setState(readFiltersFromParams(new URLSearchParams(window.location.search)));
    };
    window.addEventListener("popstate", handlePopState);
    return () => window.removeEventListener("popstate", handlePopState);
  }, []);

  const updateFilters = useCallback(
    (patch: Partial<FiltersDraft>) => setState((prev) => ({ ...prev, ...patch })),
    [],
  );
  const clearFilters = useCallback(() => setState(DEFAULT_FILTERS), []);

  const hasActiveFilters = Boolean(
    debouncedSearch.trim() ||
      state.status !== ALL_STATUS ||
      state.category !== ALL_CATEGORY ||
      state.from ||
      state.to ||
      state.sortBy !== DEFAULT_SORT,
  );

  const queryParams: Omit<EventsQueryParams, "pageNumber"> = useMemo(
    () => ({
      search: debouncedSearch.trim() || undefined,
      status: state.status !== ALL_STATUS ? (state.status as EventStatus) : undefined,
      category: state.category !== ALL_CATEGORY ? (state.category as EventCategory) : undefined,
      fromDate: state.from ? new Date(`${state.from}T00:00:00`).toISOString() : undefined,
      toDate: state.to ? new Date(`${state.to}T23:59:59`).toISOString() : undefined,
      includePast: state.status === EVENT_STATUS.Ended ? true : undefined,
      sortBy: state.sortBy,
    }),
    [debouncedSearch, state.status, state.category, state.from, state.to, state.sortBy],
  );

  return {
    ...state,
    hasActiveFilters,
    queryParams,
    updateFilters,
    clearFilters,
  };
}

export type EventFiltersState = ReturnType<typeof useEventFilters>;
