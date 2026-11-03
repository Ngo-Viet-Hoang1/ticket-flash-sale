"use client";

import { RefreshCw, Timer } from "lucide-react";
import { useCountdown } from "@/shared/hooks/useCountdown";
import { formatCountdown } from "@/shared/lib/formatters";
import { cn } from "@/shared/lib/utils";
import { Button } from "@/shared/ui/button";

interface OrderCountdownTimerProps {
  expiresAt: string;
  /** `serverTime - clientNow` captured when the order response arrived. */
  clockOffsetMs: number;
  /** Called (with jitter, capped retries) once the countdown reaches zero. */
  onExpired: () => void;
  compact?: boolean;
}

export function OrderCountdownTimer({
  expiresAt,
  clockOffsetMs,
  onExpired,
  compact = false,
}: OrderCountdownTimerProps) {
  const { remainingMs, isExpired, isExhausted, resetRetries } = useCountdown({
    targetIso: expiresAt,
    clockOffsetMs,
    onZero: onExpired,
    maxRetries: 3,
    jitterMs: 400,
    retryBackoffMs: 1500,
  });

  if (remainingMs === null) return null;

  const handleManualRefresh = () => {
    onExpired();
    resetRetries();
  };

  return (
    <div className="flex flex-wrap items-center gap-3">
      <div
        role="timer"
        aria-live="off"
        className={cn(
          "inline-flex items-center gap-1.5 rounded-md border font-mono font-bold",
          compact ? "px-2 py-0.5 text-xs" : "gap-2 px-3 py-1.5 text-lg font-black",
          isExpired
            ? "border-destructive/40 bg-destructive/10 text-destructive"
            : "border-amber-500/40 bg-amber-500/10 text-amber-700 dark:text-amber-300",
        )}
      >
        <Timer className={compact ? "h-3 w-3" : "h-4 w-4"} />
        {formatCountdown(remainingMs)}
      </div>
      {!compact && isExpired && isExhausted && (
        <Button type="button" variant="outline" size="sm" onClick={handleManualRefresh} className="gap-1.5">
          <RefreshCw className="h-3.5 w-3.5" />
          Refresh status
        </Button>
      )}
    </div>
  );
}
