import { api } from "@/shared/api";
import type { PayOrderRequest, PayOrderResponse } from "../types";

export const paymentsApi = {
  payOrder: (orderId: string, body: PayOrderRequest) =>
    api.post<PayOrderResponse>(`/v1/payments/mock/orders/${orderId}/pay`, body),
};
