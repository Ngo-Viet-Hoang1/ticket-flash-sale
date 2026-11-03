"use client";

import Link from "next/link";
import { useQueryClient } from "@tanstack/react-query";
import { toast } from "sonner";
import { getErrorMessage } from "@/shared/api";
import { formatDateTime, formatMoney } from "@/shared/lib/formatters";
import { Button } from "@/shared/ui/button";
import { Card } from "@/shared/ui/card";
import { useRefundOrderMutation } from "@/features/payments/api/paymentsMutations";
import { orderKeys } from "../api/ordersQueries";
import { CancelOrderDialog } from "./CancelOrderDialog";
import { OrderCountdownTimer } from "./OrderCountdownTimer";
import { OrderStatusBadge } from "./OrderStatusBadge";
import type { OrderSummaryDto } from "../types";

export function OrderCard({ order }: { order: OrderSummaryDto }) {
  const queryClient = useQueryClient();
  const refund = useRefundOrderMutation(order.orderId);

  const handleRefund = () => {
    refund.mutate("Requested from My Orders", {
      onSuccess: () => toast.success("Mock refund processed."),
      onError: (error) => toast.error(getErrorMessage(error, "Unable to process the refund.")),
    });
  };

  return (
    <Card className="space-y-3 border-border bg-card p-4">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <div className="space-y-0.5">
          <h2 className="text-base font-bold text-foreground">{order.eventTitle ?? "Event"}</h2>
          <p className="text-xs text-muted-foreground">
            {order.eventDate ? formatDateTime(order.eventDate) : null}
            {order.venueName ? ` · ${order.venueName}` : null}
          </p>
        </div>
        <div className="flex items-center gap-2">
          {order.status === "Pending" && (
            <OrderCountdownTimer
              compact
              expiresAt={order.expiresAt}
              clockOffsetMs={0}
              onExpired={() => void queryClient.invalidateQueries({ queryKey: orderKeys.lists() })}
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
          <Button asChild size="sm">
            <Link href={`/tickets?orderId=${order.orderId}`} prefetch={false}>
              View Tickets
            </Link>
          </Button>
        )}
        {order.status === "RefundRequired" && (
          <Button size="sm" onClick={handleRefund} disabled={refund.isPending}>
            {refund.isPending ? "Processing..." : "Process Refund"}
          </Button>
        )}
      </div>
    </Card>
  );
}
