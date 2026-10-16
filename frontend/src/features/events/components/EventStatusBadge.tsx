import { cn } from "@/shared/lib/utils";
import { Badge } from "@/shared/ui/badge";
import { EVENT_STATUS_CONFIG } from "../config/eventStatusConfig";
import { EVENT_STATUS, type EventStatus } from "../types";
import { formatSaleCountdown } from "../utils/eventFormatters";

interface EventStatusBadgeProps {
  status: EventStatus;
  saleStartAt?: string | null;
  className?: string;
}

export function EventStatusBadge({
  status,
  saleStartAt,
  className,
}: EventStatusBadgeProps) {
  const config = EVENT_STATUS_CONFIG[status];
  const countdown = formatSaleCountdown(saleStartAt, status);
  const isLive = status === EVENT_STATUS.OnSale;

  return (
    <Badge
      variant={config?.badgeVariant ?? "outline"}
      className={cn("h-5 px-2 py-0 text-[11px] font-semibold", className)}
    >
      {isLive && (
        <span
          className="mr-1.5 inline-block h-1.5 w-1.5 rounded-full bg-emerald-500 dark:bg-emerald-400 animate-pulse"
          aria-hidden="true"
        />
      )}
      {countdown || config?.badgeText || status}
    </Badge>
  );
}
