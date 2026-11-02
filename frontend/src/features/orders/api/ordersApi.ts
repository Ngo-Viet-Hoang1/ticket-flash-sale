import { api, type SliceList } from "@/shared/api";
import type {
  CreateOrderRequest,
  OrderDetails,
  OrderDetailsDto,
  OrderSummaryDto,
  OrdersQueryParams,
} from "../types";

function withClockOffset(order: OrderDetailsDto): OrderDetails {
  return { ...order, clockOffsetMs: Date.parse(order.serverTime) - Date.now() };
}

export const ordersApi = {
  createOrder: async (body: CreateOrderRequest) =>
    withClockOffset(await api.post<OrderDetailsDto>("/v1/orders", body)),
  getOrders: (params?: OrdersQueryParams) =>
    api.get<SliceList<OrderSummaryDto>>("/v1/orders", { params }),
  getOrder: async (id: string) => withClockOffset(await api.get<OrderDetailsDto>(`/v1/orders/${id}`)),
  cancelOrder: (id: string) => api.delete<void>(`/v1/orders/${id}`),
};
