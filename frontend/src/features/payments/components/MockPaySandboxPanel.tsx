"use client";

import { useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { AlertCircle, CheckCircle2, FlaskConical } from "lucide-react";
import { toast } from "sonner";
import { getErrorMessage } from "@/shared/api";
import { Button } from "@/shared/ui/button";
import { CancelOrderDialog } from "@/features/orders/components/CancelOrderDialog";
import type { OrderStatus } from "@/features/orders/types";
import { usePayOrderMutation } from "../api/paymentsMutations";
import type { PaymentStatus } from "../types";

interface MockPaySandboxPanelProps {
  orderId: string;
  status: OrderStatus;
  eventId: string;
  totalLabel?: string;
}

export function MockPaySandboxPanel({ orderId, status, eventId, totalLabel }: MockPaySandboxPanelProps) {
  const router = useRouter();
  const [lastFailureMessage, setLastFailureMessage] = useState<string | null>(null);

  const payOrder = usePayOrderMutation(orderId);
  const isBusy = payOrder.isPending;

  const handlePayAttempt = async (outcome: PaymentStatus) => {
    setLastFailureMessage(null);
    try {
      const result = await payOrder.mutateAsync({
        outcome,
        failureReason: outcome === "Failed" ? "Simulated card decline" : undefined,
      });

      if (result.paymentStatus === "Failed") {
        setLastFailureMessage("Payment failed (simulated). Please try again before the timer runs out.");
        toast.error("Payment failed. You can retry while the countdown is active.");
        return;
      }

      if (result.orderStatus === "Paid") {
        toast.success("Payment confirmed. Your tickets are ready.");
        return;
      }

      if (result.orderStatus === "RefundRequired") {
        toast.warning("Payment arrived after the hold expired. Order marked as Refund Required.");
      }
    } catch (error) {
      const message = getErrorMessage(error, "Payment simulation failed.");
      setLastFailureMessage(message);
      toast.error(message);
    }
  };

  const renderActions = () => {
    if (status === "Pending") {
      return (
        <div className="space-y-3">
          {lastFailureMessage && (
            <div className="flex items-start gap-2 rounded-md border border-destructive/40 bg-destructive/10 px-3 py-2 text-xs text-destructive">
              <AlertCircle className="mt-0.5 h-3.5 w-3.5 shrink-0" />
              <span>{lastFailureMessage}</span>
            </div>
          )}
          <div className="flex flex-wrap gap-2">
            <Button onClick={() => void handlePayAttempt("Succeeded")} disabled={isBusy} className="font-bold">
              {payOrder.isPending ? "Processing..." : totalLabel ? `Pay ${totalLabel} Now` : "Pay Now (Success)"}
            </Button>
            <Button variant="outline" onClick={() => void handlePayAttempt("Failed")} disabled={isBusy}>
              Simulate Payment Failed
            </Button>
            <CancelOrderDialog
              orderId={orderId}
              disabled={isBusy}
              className="ml-auto"
              onCancelled={() => router.push("/orders")}
            />
          </div>
        </div>
      );
    }
    if (status === "Expired") {
      return (
        <div className="space-y-2">
          <p className="text-xs text-muted-foreground">
            The 5-minute hold expired and the seats were released.
          </p>
          <Button asChild variant="ghost">
            <Link href={`/events/${eventId}`}>Back to event</Link>
          </Button>
        </div>
      );
    }
    if (status === "RefundRequired") {
      return (
        <p className="text-xs text-muted-foreground">
          Payment was received after the hold expired, so the seats could not be issued.
        </p>
      );
    }
    if (status === "Paid") {
      return (
        <div className="space-y-3">
          <div className="flex items-center gap-2 rounded-md border border-emerald-500/40 bg-emerald-500/10 px-3 py-2 text-xs font-bold text-emerald-700 dark:text-emerald-300">
            <CheckCircle2 className="h-4 w-4 shrink-0" />
            Payment confirmed — Your e-tickets are ready.
          </div>
          <div className="flex flex-wrap gap-2">
            <Button asChild size="sm">
              <Link href="/tickets">View My Tickets</Link>
            </Button>
            <Button asChild size="sm" variant="outline">
              <Link href="/">Back to Events</Link>
            </Button>
          </div>
        </div>
      );
    }
    if (status === "Refunded") {
      return (
        <p className="text-xs text-muted-foreground">
          This order has been refunded via MockPay.
        </p>
      );
    }
    return <p className="text-xs text-muted-foreground">No further payment actions for this order.</p>;
  };

  return (
    <section className="space-y-3 rounded-lg border border-border bg-card p-4">
      <div className="flex items-center gap-2 rounded-md border border-amber-500/40 bg-amber-500/10 px-3 py-2 text-xs font-bold text-amber-700 dark:text-amber-300">
        <FlaskConical className="h-4 w-4 shrink-0" />
        MockPay Sandbox Mode — No real money charged
      </div>
      {renderActions()}
    </section>
  );
}
