"use client";

import { useOrderTicketsQuery } from "@/features/tickets/api/ticketsQueries";
import { formatDateTime, formatMoney } from "@/shared/lib/formatters";
import { cn } from "@/shared/lib/utils";
import { Button } from "@/shared/ui/button";
import { Card } from "@/shared/ui/card";
import { Skeleton } from "@/shared/ui/skeleton";
import { useQueryClient } from "@tanstack/react-query";
import { ChevronDown } from "lucide-react";
import Link from "next/link";
import { useState } from "react";
import { orderKeys } from "../api/ordersQueries";
import type { OrderSummaryDto } from "../types";
import { CancelOrderDialog } from "./CancelOrderDialog";
import { OrderCountdownTimer } from "./OrderCountdownTimer";
import { OrderStatusBadge } from "./OrderStatusBadge";

export function OrderCard({ order }: { order: OrderSummaryDto }) {
  const queryClient = useQueryClient();
  const [showTickets, setShowTickets] = useState(false);
  const orderTickets = useOrderTicketsQuery(
    order.orderId,
    showTickets && order.status === "Paid",
  );

  const renderOrderTickets = () => {
    if (orderTickets.isLoading) {
      return <Skeleton className="h-14 w-full" />;
    }
    if (orderTickets.isError) {
      return (
        <div className="flex items-center justify-between gap-2 text-xs text-muted-foreground">
          <span>Unable to load tickets.</span>
          <Button
            size="sm"
            variant="outline"
            onClick={() => void orderTickets.refetch()}
          >
            Retry
          </Button>
        </div>
      );
    }
    const items = orderTickets.data?.items ?? [];
    if (items.length === 0) {
      return (
        <p className="text-xs text-muted-foreground">
          No tickets found for this order.
        </p>
      );
    }
    return (
      <ul className="divide-y divide-border/60">
        {items.map((t) => (
          <li
            key={t.ticketId}
            className="flex items-center justify-between gap-2 py-2 first:pt-0 last:pb-0"
          >
            <div className="min-w-0 space-y-0.5">
              <p className="text-xs font-semibold text-foreground">
                {t.sectionName} · Row {t.rowLabel} Seat {t.seatNumber}
              </p>
              <p className="text-[11px] text-muted-foreground">
                {t.tierName} · <span className="font-mono">{t.ticketCode}</span>
              </p>
            </div>
            <Button asChild variant="outline" size="sm">
              <Link href={`/tickets/${t.ticketId}`} prefetch={false}>
                QR Pass
              </Link>
            </Button>
          </li>
        ))}
      </ul>
    );
  };

  return (
    <Card
      className={cn(
        "space-y-3 border-border bg-card p-4",
        (order.status === "Expired" || order.status === "Cancelled") && "opacity-75",
      )}
    >
      <div className="flex flex-wrap items-start justify-between gap-2">
        <div className="space-y-0.5">
          <h2 className="text-base font-bold text-foreground">
            {order.event?.title ?? "Event"}
          </h2>
          <p className="text-xs text-muted-foreground">
            {order.event?.eventDate
              ? formatDateTime(order.event.eventDate)
              : null}
            {order.event?.venueName ? ` · ${order.event.venueName}` : null}
          </p>
        </div>
        <div className="flex items-center gap-2">
          {order.status === "Pending" && (
            <OrderCountdownTimer
              compact
              expiresAt={order.expiresAt}
              clockOffsetMs={0}
              onExpired={() =>
                void queryClient.invalidateQueries({
                  queryKey: orderKeys.lists(),
                })
              }
            />
          )}
          <OrderStatusBadge status={order.status} />
        </div>
      </div>

      <div className="flex flex-wrap items-center justify-between gap-2 text-xs text-muted-foreground">
        <span>
          {order.seatCount} seat(s) · Ordered {formatDateTime(order.createdAt)}
        </span>
        <span className="font-mono text-sm font-black text-foreground">
          {formatMoney(order.totalAmount, order.currency)}
        </span>
      </div>

      <div className="flex flex-wrap gap-2">
        {order.status === "Pending" && (
          <>
            <Button asChild size="sm">
              <Link href={`/checkout/${order.orderId}`} prefetch={false}>
                Resume Checkout
              </Link>
            </Button>
            <CancelOrderDialog orderId={order.orderId} size="sm" />
          </>
        )}
        {order.status === "Paid" && (
          <Button
            type="button"
            size="sm"
            variant="outline"
            onClick={() => setShowTickets((prev) => !prev)}
            className="gap-1.5"
          >
            <ChevronDown className={cn("h-3.5 w-3.5 transition-transform", showTickets && "rotate-180")} />
            {showTickets ? "Hide Tickets" : "View Tickets"}
          </Button>
        )}
      </div>

      {showTickets && order.status === "Paid" && (
        <div className="rounded-md border border-border/70 bg-muted/30 p-3">
          {renderOrderTickets()}
        </div>
      )}
    </Card>
  );
}
