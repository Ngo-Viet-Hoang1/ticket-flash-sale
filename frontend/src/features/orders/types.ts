export const ORDER_STATUSES = [
  "Pending",
  "Paid",
  "Cancelled",
  "Expired",
  "RefundRequired",
  "Refunded",
] as const;

export type OrderStatus = (typeof ORDER_STATUSES)[number];

export interface OrderItemDto {
  eventSeatId: string;
  sectionName: string;
  seatLabel: string;
  tierName: string;
  unitPrice: number;
}

export interface OrderDetailsDto {
  orderId: string;
  eventId: string;
  eventTitle?: string | null;
  eventDate?: string | null;
  venueName?: string | null;
  status: OrderStatus;
  totalAmount: number;
  currency: string;
  expiresAt: string;
  serverTime: string;
  createdAt: string;
  items: OrderItemDto[];
}

/** Order details plus `serverTime - clientNow` captured when the response arrived. */
export interface OrderDetails extends OrderDetailsDto {
  clockOffsetMs: number;
}

export interface OrderSummaryDto {
  orderId: string;
  eventId: string;
  eventTitle?: string | null;
  eventDate?: string | null;
  venueName?: string | null;
  status: OrderStatus;
  totalAmount: number;
  currency: string;
  seatCount: number;
  expiresAt: string;
  createdAt: string;
}

export interface CreateOrderRequest {
  eventId: string;
  eventSeatIds: string[];
}

export interface OrdersQueryParams {
  status?: OrderStatus;
  pageNumber?: number;
  pageSize?: number;
}
