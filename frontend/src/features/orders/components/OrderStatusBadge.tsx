import { Badge, type BadgeProps } from "@/shared/ui/badge";
import type { OrderStatus } from "../types";

export const ORDER_STATUS_UI: Record<
  OrderStatus,
  { label: string; variant: NonNullable<BadgeProps["variant"]> }
> = {
  Pending: { label: "Pending Payment", variant: "warning" },
  Paid: { label: "Paid", variant: "success" },
  Cancelled: { label: "Cancelled", variant: "secondary" },
  Expired: { label: "Expired", variant: "secondary" },
  RefundRequired: { label: "Refund Required", variant: "destructive" },
  Refunded: { label: "Refunded", variant: "outline" },
};

export function OrderStatusBadge({ status }: { status: OrderStatus }) {
  const { label, variant } = ORDER_STATUS_UI[status];
  return <Badge variant={variant}>{label}</Badge>;
}
