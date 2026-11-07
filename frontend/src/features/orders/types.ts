import type { components } from "@/shared/api/schema";
import type { PaginationParams } from "@/shared/api/types";
import type { EventBrief } from "@/shared/types";

export type OrderStatus = components["schemas"]["OrderStatus"];
export type OrderItemDto = components["schemas"]["OrderItemDto"];
export type OrderDetailsDto = components["schemas"]["OrderDetailsDto"];
export type OrderDetailsResponse = components["schemas"]["OrderDetailsResponse"];
export type OrderSummaryDto = components["schemas"]["OrderSummaryResponse"];
export type CreateOrderRequest = components["schemas"]["CreateOrderRequest"];

export const CUSTOMER_ORDER_FILTERS = [
  "Pending",
  "Paid",
  "Cancelled",
  "Expired",
] as const satisfies readonly OrderStatus[];

export const ORDER_STATUSES = [
  "Pending",
  "Paid",
  "Cancelled",
  "Expired",
  "RefundRequired",
  "Refunded",
] as const satisfies readonly OrderStatus[];

/** Order details plus `serverTime - clientNow` captured when the response arrived. */
export type OrderDetails = Omit<OrderDetailsResponse, "event"> & {
  event?: EventBrief | null;
  clockOffsetMs: number;
};

export interface OrdersQueryParams extends PaginationParams {
  status?: OrderStatus;
}
