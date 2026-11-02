export type PaymentStatus = "Pending" | "Succeeded" | "Failed" | "Refunded";
export type WebhookOutcome = "OrderConfirmed" | "PaymentFailed" | "RefundRequired" | "Ignored";

export interface PaymentSessionDto {
  paymentId: string;
  orderId: string;
  provider: string;
  amount: number;
  currency: string;
  status: PaymentStatus;
  expiresAt: string;
  serverTime: string;
}

export interface SimulatePaymentRequest {
  outcome: "Succeeded" | "Failed";
  failureReason?: string;
  providerEventId?: string;
}

export interface PaymentWebhookResultDto {
  providerEventId: string;
  paymentId: string;
  orderId: string;
  paymentStatus: PaymentStatus;
  orderStatus: string;
  outcome: WebhookOutcome;
  duplicate: boolean;
}

export interface RefundDto {
  refundId: string;
  paymentId: string;
  orderId: string;
  amount: number;
  currency: string;
  status: string;
  reason: string | null;
  providerRefundId: string | null;
  createdAt: string;
}
