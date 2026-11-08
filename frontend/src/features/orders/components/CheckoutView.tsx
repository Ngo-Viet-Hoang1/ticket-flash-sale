"use client";

import Link from "next/link";
import { AlertCircle, ArrowLeft } from "lucide-react";
import { ApiError, HttpStatus } from "@/shared/api";
import { useRequireAuth } from "@/shared/hooks/useRequireAuth";
import { formatDateTime, formatMoney } from "@/shared/lib/formatters";
import { Button } from "@/shared/ui/button";
import { Card } from "@/shared/ui/card";
import { Skeleton } from "@/shared/ui/skeleton";
import { MockPaySandboxPanel } from "@/features/payments/components/MockPaySandboxPanel";
import { useOrderQuery } from "../api/ordersQueries";
import { OrderCountdownTimer } from "./OrderCountdownTimer";
import { OrderStatusBadge } from "./OrderStatusBadge";

export function CheckoutView({ orderId }: { orderId: string }) {
  const isAuthed = useRequireAuth();
  const { data: order, isLoading, isError, error, refetch } = useOrderQuery(orderId, isAuthed);

  if (!isAuthed || isLoading) {
    return (
      <div className="mx-auto max-w-3xl space-y-4 px-4 py-8">
        <Skeleton className="h-10 w-64" />
        <Skeleton className="h-64 w-full" />
      </div>
    );
  }

  if (isError || !order) {
    const isNotFoundOrForbidden =
      error instanceof ApiError &&
      (error.status === HttpStatus.NOT_FOUND || error.status === HttpStatus.FORBIDDEN);

    if (!isError || isNotFoundOrForbidden) {
      return (
        <div className="mx-auto flex min-h-[50vh] max-w-lg flex-col items-center justify-center gap-3 px-4 py-16 text-center">
          <AlertCircle className="h-8 w-8 text-destructive" />
          <h1 className="text-xl font-bold text-foreground">Order not found</h1>
          <p className="text-xs text-muted-foreground">
            This order does not exist or you do not have access to it.
          </p>
          <Button asChild size="sm">
            <Link href="/orders">Go to My Orders</Link>
          </Button>
        </div>
      );
    }

    return (
      <div className="mx-auto flex min-h-[50vh] max-w-lg flex-col items-center justify-center gap-3 px-4 py-16 text-center">
        <AlertCircle className="h-8 w-8 text-destructive" />
        <h1 className="text-xl font-bold text-foreground">Unable to load order</h1>
        <Button size="sm" variant="outline" onClick={() => void refetch()}>
          Try again
        </Button>
      </div>
    );
  }

  return (
    <div className="mx-auto max-w-3xl space-y-4 px-4 py-8 sm:px-6">
      <Button asChild variant="ghost" size="sm" className="gap-1.5 text-xs text-muted-foreground">
        <Link href="/orders">
          <ArrowLeft className="h-4 w-4" />
          My Orders
        </Link>
      </Button>

      <Card className="space-y-4 border-border bg-card p-5">
        <div className="flex flex-wrap items-start justify-between gap-3">
          <div className="space-y-1">
            <h1 className="text-xl font-black text-foreground">{order.event?.title ?? "Your order"}</h1>
            <p className="text-xs text-muted-foreground">
              {order.event?.eventDate ? formatDateTime(order.event.eventDate) : null}
              {order.event?.venueName ? ` · ${order.event.venueName}` : null}
            </p>
          </div>
          <OrderStatusBadge status={order.status} />
        </div>

        {order.status === "Pending" && (
          <div className="space-y-1">
            <p className="text-xs font-semibold text-muted-foreground">Complete payment within</p>
            <OrderCountdownTimer
              key={order.expiresAt}
              expiresAt={order.expiresAt}
              clockOffsetMs={order.clockOffsetMs}
              onExpired={() => void refetch()}
            />
          </div>
        )}

        <ul className="divide-y divide-border/60 rounded-md border border-border/60">
          {order.items.map((item) => (
            <li key={item.eventSeatId} className="flex items-center justify-between gap-3 px-3 py-2 text-xs">
              <span className="font-semibold text-foreground">
                {item.sectionName} · {item.seatLabel}
                <span className="ml-2 font-normal text-muted-foreground">{item.tierName}</span>
              </span>
              <span className="font-mono text-foreground">{formatMoney(item.unitPrice, order.currency)}</span>
            </li>
          ))}
        </ul>

        <div className="flex items-center justify-between border-t border-border/60 pt-3 text-sm">
          <span className="font-semibold text-muted-foreground">Total</span>
          <span className="font-mono text-lg font-black text-primary">
            {formatMoney(order.totalAmount, order.currency)}
          </span>
        </div>
      </Card>

      <MockPaySandboxPanel
        key={order.orderId}
        orderId={order.orderId}
        status={order.status}
        eventId={order.eventId}
        totalLabel={formatMoney(order.totalAmount, order.currency)}
      />
    </div>
  );
}
