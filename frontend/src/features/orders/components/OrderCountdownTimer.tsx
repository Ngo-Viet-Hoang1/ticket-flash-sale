"use client";

import { Timer } from "lucide-react";
import { useCountdown } from "@/shared/hooks/useCountdown";
import { formatCountdown } from "@/shared/lib/formatters";
import { cn } from "@/shared/lib/utils";

interface OrderCountdownTimerProps {
  expiresAt: string;
  /** `serverTime - clientNow` captured when the order response arrived. */
  clockOffsetMs: number;
  /** Called once the countdown reaches zero. */
  onExpired: () => void;
  compact?: boolean;
}

export function OrderCountdownTimer({
  expiresAt,
  clockOffsetMs,
  onExpired,
  compact = false,
}: OrderCountdownTimerProps) {
  const { remainingMs, isExpired } = useCountdown({
    targetIso: expiresAt,
    clockOffsetMs,
    onZero: onExpired,
  });

  if (remainingMs === null) return null;

  const isUrgent = isExpired || remainingMs <= 60_000;

  return (
    <div
      role="timer"
      aria-live="off"
      className={cn(
        "inline-flex items-center gap-1.5 rounded-md border font-mono font-bold",
        compact ? "px-2 py-0.5 text-xs" : "gap-2 px-3 py-1.5 text-lg font-black",
        isUrgent
          ? "border-destructive/40 bg-destructive/10 text-destructive"
          : "border-amber-500/40 bg-amber-500/10 text-amber-700 dark:text-amber-300",
      )}
    >
      <Timer className={compact ? "h-3 w-3" : "h-4 w-4"} />
      {formatCountdown(remainingMs)}
    </div>
  );
}
