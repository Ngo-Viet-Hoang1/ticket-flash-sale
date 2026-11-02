import { api } from "@/shared/api";
import type {
  PaymentSessionDto,
  PaymentWebhookResultDto,
  RefundDto,
  SimulatePaymentRequest,
} from "../types";

export const paymentsApi = {
  checkout: (orderId: string) => api.post<PaymentSessionDto>("/v1/payments/checkout", { orderId }),
  simulatePayment: ({ paymentId, ...body }: SimulatePaymentRequest & { paymentId: string }) =>
    api.post<PaymentWebhookResultDto>(`/v1/payments/${paymentId}/simulate`, body),
  simulateLatePayment: (orderId: string) =>
    api.post<PaymentWebhookResultDto>(`/v1/payments/orders/${orderId}/simulate-late`),
  refundOrder: (orderId: string, reason?: string) =>
    api.post<RefundDto>(`/v1/payments/orders/${orderId}/refund`, { reason }),
};
