import { useMutation, useQueryClient } from "@tanstack/react-query";
import { eventKeys } from "@/features/events/api/eventsQueries";
import { ordersApi } from "./ordersApi";
import { orderKeys } from "./ordersQueries";

export const useCreateOrderMutation = () => {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ordersApi.createOrder,
    meta: { suppressToast: true },
    onSuccess: (order) => {
      queryClient.setQueryData(orderKeys.detail(order.orderId), order);
      void queryClient.invalidateQueries({ queryKey: eventKeys.detail(order.eventId) });
      void queryClient.invalidateQueries({ queryKey: orderKeys.lists() });
    },
  });
};

export const useCancelOrderMutation = () => {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ordersApi.cancelOrder,
    meta: { suppressToast: true },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: orderKeys.all });
      void queryClient.invalidateQueries({ queryKey: eventKeys.details() });
    },
  });
};
