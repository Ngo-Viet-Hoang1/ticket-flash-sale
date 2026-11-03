"use client";

import { useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { AlertCircle, FlaskConical } from "lucide-react";
import { toast } from "sonner";
import { getErrorMessage } from "@/shared/api";
import { Button } from "@/shared/ui/button";
import { CancelOrderDialog } from "@/features/orders/components/CancelOrderDialog";
import type { OrderStatus } from "@/features/orders/types";
import {
  useCheckoutMutation,
  useRefundOrderMutation,
  useSimulateLatePaymentMutation,
  useSimulatePaymentMutation,
} from "../api/paymentsMutations";

interface MockPaySandboxPanelProps {
  orderId: string;
  status: OrderStatus;
  eventId: string;
}

export function MockPaySandboxPanel({ orderId, status, eventId }: MockPaySandboxPanelProps) {
  const router = useRouter();
  const [lastFailureMessage, setLastFailureMessage] = useState<string | null>(null);

  const checkout = useCheckoutMutation(orderId);
  const simulate = useSimulatePaymentMutation(orderId);
  const simulateLate = useSimulateLatePaymentMutation(orderId);
  const refund = useRefundOrderMutation(orderId);

  const isBusy = checkout.isPending || simulate.isPending || simulateLate.isPending || refund.isPending;

  const handlePayAttempt = async (outcome: "Succeeded" | "Failed") => {
    setLastFailureMessage(null);
    try {
      const session = await checkout.mutateAsync();
      const result = await simulate.mutateAsync({
        paymentId: session.paymentId,
        outcome,
        failureReason: outcome === "Failed" ? "Simulated card decline" : undefined,
      });

      if (outcome === "Failed") {
        setLastFailureMessage("Payment failed (simulated). Please try again before the timer runs out.");
        toast.error("Payment failed. You can retry while the countdown is active.");
        return;
      }

      if (result.outcome === "OrderConfirmed") {
        toast.success("Payment successful. Your tickets are ready.");
        router.push(`/tickets?orderId=${orderId}`);
        return;
      }

      toast.warning("Payment arrived after the hold expired. A refund is required.");
    } catch (error) {
      const message = getErrorMessage(error, "Payment simulation failed.");
      setLastFailureMessage(message);
      toast.error(message);
    }
  };

  const handleLatePayment = async () => {
    setLastFailureMessage(null);
    try {
      await simulateLate.mutateAsync();
      toast.warning("Late payment arrived after hold expiry. Order marked as Refund Required.");
    } catch (error) {
      toast.error(getErrorMessage(error, "Unable to simulate late payment."));
    }
  };

  const handleRefund = () => {
    refund.mutate("Late payment after hold expiry", {
      onSuccess: () => toast.success("Mock refund processed."),
      onError: (error) => toast.error(getErrorMessage(error, "Unable to process the refund.")),
    });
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
              {checkout.isPending || simulate.isPending ? "Processing..." : "Pay Now (Success)"}
            </Button>
            <Button variant="outline" onClick={() => void handlePayAttempt("Failed")} disabled={isBusy}>
              Simulate Payment Failed
            </Button>
            <CancelOrderDialog orderId={orderId} disabled={isBusy} onCancelled={() => router.push("/orders")} />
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
          <div className="flex flex-wrap gap-2">
            <Button variant="outline" onClick={() => void handleLatePayment()} disabled={isBusy}>
              {simulateLate.isPending ? "Simulating..." : "Simulate Late Payment (After Expiry)"}
            </Button>
            <Button asChild variant="ghost">
              <Link href={`/events/${eventId}`}>Back to event</Link>
            </Button>
          </div>
        </div>
      );
    }
    if (status === "RefundRequired") {
      return (
        <div className="space-y-2">
          <p className="text-xs text-muted-foreground">
            Payment was received after the hold expired, so the seats could not be issued.
          </p>
          <Button onClick={handleRefund} disabled={isBusy}>
            {refund.isPending ? "Processing refund..." : "Process Mock Refund"}
          </Button>
        </div>
      );
    }
    if (status === "Paid") {
      return (
        <Button asChild>
          <Link href={`/tickets?orderId=${orderId}`}>View My Tickets</Link>
        </Button>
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
