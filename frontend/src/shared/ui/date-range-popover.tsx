"use client";

import { useState } from "react";
import { Calendar as CalendarIcon } from "lucide-react";
import { cn } from "@/shared/lib/utils";
import { Button } from "@/shared/ui/button";
import { Input } from "@/shared/ui/input";
import { Popover, PopoverContent, PopoverTrigger } from "@/shared/ui/popover";

function formatLocalIsoDate(date: Date): string {
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, "0");
  const day = String(date.getDate()).padStart(2, "0");
  return `${year}-${month}-${day}`;
}

function getQuickDateRange(shortcut: "THIS_WEEKEND" | "THIS_MONTH"): { from: string; to: string } {
  const now = new Date();

  if (shortcut === "THIS_WEEKEND") {
    const day = now.getDay();
    const diffToFriday = (5 - day + 7) % 7;
    const friday = new Date(now);
    friday.setDate(now.getDate() + diffToFriday);
    const sunday = new Date(friday);
    sunday.setDate(friday.getDate() + 2);
    return {
      from: formatLocalIsoDate(friday),
      to: formatLocalIsoDate(sunday),
    };
  }

  const endOfMonth = new Date(now.getFullYear(), now.getMonth() + 1, 0);
  return {
    from: formatLocalIsoDate(now),
    to: formatLocalIsoDate(endOfMonth),
  };
}

export function formatDateRangeDisplay(fromDate?: string, toDate?: string): string {
  if (!fromDate && !toDate) return "All Dates";

  const formatShort = (dateStr: string) => {
    const parsed = new Date(`${dateStr}T00:00:00`);
    return Number.isNaN(parsed.getTime())
      ? dateStr
      : parsed.toLocaleDateString("en-US", { month: "short", day: "numeric" });
  };

  if (fromDate && toDate) return `${formatShort(fromDate)} – ${formatShort(toDate)}`;
  if (fromDate) return `From ${formatShort(fromDate)}`;
  return `Until ${formatShort(toDate!)}`;
}

function DateRangeDraftForm({
  initialFrom,
  initialTo,
  onApply,
  onReset,
}: {
  initialFrom?: string;
  initialTo?: string;
  onApply: (from?: string, to?: string) => void;
  onReset: () => void;
}) {
  const [draftFrom, setDraftFrom] = useState(initialFrom ?? "");
  const [draftTo, setDraftTo] = useState(initialTo ?? "");
  const isDateInvalid = Boolean(draftFrom && draftTo && draftTo < draftFrom);

  const applyShortcut = (shortcut: "THIS_WEEKEND" | "THIS_MONTH") => {
    const range = getQuickDateRange(shortcut);
    setDraftFrom(range.from);
    setDraftTo(range.to);
  };

  return (
    <PopoverContent
      align="end"
      collisionPadding={12}
      className="w-[min(20rem,calc(100vw-2rem))] space-y-4 p-4 shadow-xl"
    >
      <div className="space-y-1">
        <h4 className="text-xs font-bold text-foreground">Choose Date Range</h4>
        <p className="text-[11px] text-muted-foreground">
          Select starting and ending dates to explore upcoming events.
        </p>
      </div>

      <div className="flex items-center gap-2">
        <Button type="button" variant="secondary" size="sm" onClick={() => applyShortcut("THIS_WEEKEND")}>
          This Weekend
        </Button>
        <Button type="button" variant="secondary" size="sm" onClick={() => applyShortcut("THIS_MONTH")}>
          This Month
        </Button>
      </div>

      <div className="grid grid-cols-2 gap-3 text-xs">
        <div className="space-y-1">
          <label htmlFor="date-from" className="block text-[11px] font-semibold text-muted-foreground">
            From Date
          </label>
          <Input
            id="date-from"
            type="date"
            value={draftFrom}
            onChange={(e) => setDraftFrom(e.target.value)}
            className="h-8 text-xs"
          />
        </div>

        <div className="space-y-1">
          <label htmlFor="date-to" className="block text-[11px] font-semibold text-muted-foreground">
            To Date
          </label>
          <Input
            id="date-to"
            type="date"
            min={draftFrom || undefined}
            value={draftTo}
            onChange={(e) => setDraftTo(e.target.value)}
            className="h-8 text-xs"
          />
        </div>
      </div>

      {isDateInvalid && (
        <p className="text-[11px] font-medium text-destructive">
          To date must be after or equal to from date.
        </p>
      )}

      <div className="flex items-center justify-between border-t border-border pt-3">
        <Button
          type="button"
          variant="ghost"
          size="sm"
          onClick={onReset}
          className="text-muted-foreground"
        >
          Reset
        </Button>

        <Button
          type="button"
          size="sm"
          disabled={isDateInvalid}
          onClick={() => onApply(draftFrom || undefined, draftTo || undefined)}
        >
          Apply Dates
        </Button>
      </div>
    </PopoverContent>
  );
}

export interface DateRangePopoverProps {
  from?: string;
  to?: string;
  onApply: (from?: string, to?: string) => void;
  onReset: () => void;
  label?: string;
  className?: string;
}

export function DateRangePopover({
  from,
  to,
  onApply,
  onReset,
  label = "Filter by date range",
  className,
}: DateRangePopoverProps) {
  const [open, setOpen] = useState(false);
  const hasDateFilter = Boolean(from || to);

  return (
    <Popover open={open} onOpenChange={setOpen}>
      <PopoverTrigger asChild>
        <Button
          type="button"
          variant="outline"
          className={cn(
            "h-10 gap-2 px-3 text-xs bg-background/80",
            hasDateFilter
              ? "border-primary bg-primary/10 text-primary font-semibold"
              : "text-muted-foreground hover:text-foreground",
            className
          )}
          aria-label={label}
        >
          <CalendarIcon className="h-4 w-4 shrink-0" aria-hidden="true" />
          <span className="truncate max-w-[120px] sm:max-w-none">
            {formatDateRangeDisplay(from, to)}
          </span>
        </Button>
      </PopoverTrigger>

      {open && (
        <DateRangeDraftForm
          initialFrom={from}
          initialTo={to}
          onApply={(nextFrom, nextTo) => {
            onApply(nextFrom, nextTo);
            setOpen(false);
          }}
          onReset={() => {
            onReset();
            setOpen(false);
          }}
        />
      )}
    </Popover>
  );
}
