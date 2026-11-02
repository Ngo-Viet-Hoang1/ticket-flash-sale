import { useMutation, useQueryClient } from "@tanstack/react-query";
import { orderKeys } from "@/features/orders/api/ordersQueries";
import { ticketKeys } from "@/features/tickets/api/ticketsQueries";
import { paymentsApi } from "./paymentsApi";
import type { SimulatePaymentRequest } from "../types";

function useInvalidateOrderState(orderId: string) {
  const queryClient = useQueryClient();
  return () => {
    void queryClient.invalidateQueries({ queryKey: orderKeys.detail(orderId) });
    void queryClient.invalidateQueries({ queryKey: orderKeys.lists() });
    void queryClient.invalidateQueries({ queryKey: ticketKeys.all });
  };
}

export const useCheckoutMutation = (orderId: string) => {
  const invalidate = useInvalidateOrderState(orderId);
  return useMutation({
    mutationFn: () => paymentsApi.checkout(orderId),
    meta: { suppressToast: true },
    onSettled: invalidate,
  });
};

export const useSimulatePaymentMutation = (orderId: string) => {
  const invalidate = useInvalidateOrderState(orderId);
  return useMutation({
    mutationFn: (payload: SimulatePaymentRequest & { paymentId: string }) =>
      paymentsApi.simulatePayment(payload),
    meta: { suppressToast: true },
    onSettled: invalidate,
  });
};

export const useSimulateLatePaymentMutation = (orderId: string) => {
  const invalidate = useInvalidateOrderState(orderId);
  return useMutation({
    mutationFn: () => paymentsApi.simulateLatePayment(orderId),
    meta: { suppressToast: true },
    onSettled: invalidate,
  });
};

export const useRefundOrderMutation = (orderId: string) => {
  const invalidate = useInvalidateOrderState(orderId);
  return useMutation({
    mutationFn: (reason?: string) => paymentsApi.refundOrder(orderId, reason),
    meta: { suppressToast: true },
    onSuccess: invalidate,
  });
};
