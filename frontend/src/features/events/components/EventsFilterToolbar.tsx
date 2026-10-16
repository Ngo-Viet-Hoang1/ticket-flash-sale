"use client";

import { ArrowUpDown, RotateCcw, Search, X } from "lucide-react";
import { cn } from "@/shared/lib/utils";
import { Button } from "@/shared/ui/button";
import { DateRangePopover } from "@/shared/ui/date-range-popover";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/shared/ui/select";
import {
  EVENT_CATEGORIES,
  EVENT_SORT_OPTIONS,
  EVENT_STATUS_FILTERS,
} from "../config/eventStatusConfig";
import type { EventFiltersState } from "../hooks/useEventFilters";
import type { EventSortOption } from "../types";

interface FilterPillGroupProps<T extends string> {
  options: readonly { label: string; value: T }[];
  value: T;
  onChange: (value: T) => void;
  label: string;
  tone?: "primary" | "subtle";
}

function FilterPillGroup<T extends string>({
  options,
  value,
  onChange,
  label,
  tone = "primary",
}: FilterPillGroupProps<T>) {
  return (
    <div
      role="tablist"
      aria-label={label}
      className={cn(
        "flex items-center gap-1.5 overflow-x-auto scrollbar-none",
        tone === "primary" ? "pb-1" : "pb-0.5",
      )}
    >
      {options.map((option) => {
        const isActive = value === option.value;
        const styleClass =
          tone === "primary"
            ? isActive
              ? "bg-primary text-primary-foreground shadow-xs"
              : "border border-border/80 bg-card text-foreground/80 hover:border-primary/50 hover:text-foreground"
            : isActive
              ? "bg-foreground text-background font-semibold"
              : "bg-muted/70 text-muted-foreground hover:bg-muted hover:text-foreground";

        return (
          <button
            key={option.value}
            role="tab"
            aria-selected={isActive}
            type="button"
            onClick={() => onChange(option.value)}
            className={cn(
              "whitespace-nowrap rounded-full transition-colors focus-visible:outline-hidden focus-visible:ring-2 focus-visible:ring-primary",
              tone === "primary" ? "px-3.5 py-1.5 text-xs font-semibold" : "px-3 py-1 text-xs font-medium",
              styleClass,
            )}
          >
            {option.label}
          </button>
        );
      })}
    </div>
  );
}

interface EventsFilterToolbarProps {
  filters: EventFiltersState;
}

export function EventsFilterToolbar({ filters }: EventsFilterToolbarProps) {
  const {
    search,
    status,
    category,
    sortBy,
    from,
    to,
    hasActiveFilters,
    updateFilters,
    clearFilters,
  } = filters;

  return (
    <div className="space-y-3 border-b border-border/60 pb-5">
      <div className="flex flex-col gap-3 lg:flex-row lg:items-center lg:justify-between">
        <FilterPillGroup
          options={EVENT_CATEGORIES}
          value={category}
          onChange={(nextCategory) => updateFilters({ category: nextCategory })}
          label="Filter events by category"
        />

        <div className="flex w-full shrink-0 items-center rounded-full border border-border bg-card p-1 shadow-sm transition-colors focus-within:border-primary focus-within:ring-2 focus-within:ring-primary/20 lg:w-[440px]">
          <div className="relative min-w-0 flex-1">
            <Search
              className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-primary"
              aria-hidden="true"
            />
            <input
              type="text"
              inputMode="search"
              role="searchbox"
              placeholder="Search events, artists, teams..."
              value={search}
              onChange={(e) => updateFilters({ search: e.target.value })}
              className="h-9 w-full bg-transparent pl-9 pr-7 text-sm text-foreground placeholder:text-muted-foreground focus:outline-none"
              aria-label="Search events by title"
            />
            {search && (
              <button
                type="button"
                onClick={() => updateFilters({ search: "" })}
                className="absolute right-1.5 top-1/2 -translate-y-1/2 rounded-full p-1 text-muted-foreground hover:bg-muted hover:text-foreground"
                aria-label="Clear search query"
              >
                <X className="h-3.5 w-3.5" />
              </button>
            )}
          </div>

          <span className="mx-1 h-5 w-px shrink-0 bg-border" aria-hidden="true" />

          <DateRangePopover
            from={from}
            to={to}
            onApply={(f, t) => updateFilters({ from: f || undefined, to: t || undefined })}
            onReset={() => updateFilters({ from: undefined, to: undefined })}
            label="Filter events by date range"
            className="h-9 shrink-0 rounded-full border-0 bg-transparent px-3 text-xs shadow-none hover:bg-muted/70"
          />
        </div>
      </div>

      <div className="flex flex-col gap-2 sm:flex-row sm:items-center sm:justify-between">
        <FilterPillGroup
          options={EVENT_STATUS_FILTERS}
          value={status}
          onChange={(nextStatus) => updateFilters({ status: nextStatus })}
          label="Filter events by availability"
          tone="subtle"
        />

        <div className="flex flex-wrap items-center gap-2">
          <Select
            value={sortBy}
            onValueChange={(val) => updateFilters({ sortBy: val as EventSortOption })}
          >
            <SelectTrigger className="h-9 w-auto min-w-[136px] gap-2 rounded-full bg-card px-3 text-xs">
              <ArrowUpDown className="h-3.5 w-3.5 shrink-0 text-muted-foreground" />
              <SelectValue placeholder="Sort" />
            </SelectTrigger>
            <SelectContent>
              {EVENT_SORT_OPTIONS.map(({ label, value }) => (
                <SelectItem key={value} value={value} className="text-xs">
                  {label}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>

          {hasActiveFilters && (
            <Button
              type="button"
              variant="ghost"
              size="sm"
              onClick={clearFilters}
              className="h-9 gap-1.5 rounded-full px-3 text-xs text-muted-foreground hover:text-destructive"
              aria-label="Reset all applied filters"
            >
              <RotateCcw className="h-3.5 w-3.5" />
              <span>Reset</span>
            </Button>
          )}
        </div>
      </div>
    </div>
  );
}
