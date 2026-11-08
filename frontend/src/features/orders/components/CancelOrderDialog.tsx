"use client";

import { useState } from "react";
import { toast } from "sonner";
import { getErrorMessage } from "@/shared/api";
import { cn } from "@/shared/lib/utils";
import { Button } from "@/shared/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  DialogTrigger,
} from "@/shared/ui/dialog";
import { useCancelOrderMutation } from "../api/ordersMutations";

interface CancelOrderDialogProps {
  orderId: string;
  size?: "sm" | "default";
  disabled?: boolean;
  className?: string;
  onCancelled?: () => void;
}

export function CancelOrderDialog({
  orderId,
  size = "default",
  disabled = false,
  className,
  onCancelled,
}: CancelOrderDialogProps) {
  const [open, setOpen] = useState(false);
  const cancelOrder = useCancelOrderMutation();

  const handleConfirm = () => {
    cancelOrder.mutate(orderId, {
      onSuccess: () => {
        toast.success("Order cancelled. Your seats have been released.");
        setOpen(false);
        onCancelled?.();
      },
      onError: (error) => toast.error(getErrorMessage(error, "Unable to cancel this order.")),
    });
  };

  return (
    <Dialog open={open} onOpenChange={setOpen}>
      <DialogTrigger asChild>
        <Button
          size={size}
          variant="ghost"
          disabled={disabled}
          className={cn("text-muted-foreground hover:text-destructive", className)}
        >
          Cancel Order
        </Button>
      </DialogTrigger>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Cancel this order?</DialogTitle>
          <DialogDescription>
            Your held seats will be released immediately and may be taken by other buyers.
          </DialogDescription>
        </DialogHeader>
        <DialogFooter>
          <Button variant="outline" onClick={() => setOpen(false)} disabled={cancelOrder.isPending}>
            Keep Order
          </Button>
          <Button variant="destructive" onClick={handleConfirm} disabled={cancelOrder.isPending}>
            {cancelOrder.isPending ? "Cancelling..." : "Cancel Order"}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
