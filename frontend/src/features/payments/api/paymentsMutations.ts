import { useMutation, useQueryClient } from "@tanstack/react-query";
import { orderKeys } from "@/features/orders/api/ordersQueries";
import { ticketKeys } from "@/features/tickets/api/ticketsQueries";
import { paymentsApi } from "./paymentsApi";
import type { PayOrderRequest } from "../types";

export const usePayOrderMutation = (orderId: string) => {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (body: PayOrderRequest) => paymentsApi.payOrder(orderId, body),
    meta: { suppressToast: true },
    onSettled: () => {
      void queryClient.invalidateQueries({ queryKey: orderKeys.detail(orderId) });
      void queryClient.invalidateQueries({ queryKey: orderKeys.lists() });
      void queryClient.invalidateQueries({ queryKey: ticketKeys.all });
    },
  });
};
