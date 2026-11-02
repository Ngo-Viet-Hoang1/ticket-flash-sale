import { keepPreviousData, useInfiniteQuery, useQuery } from "@tanstack/react-query";
import { ordersApi } from "./ordersApi";
import type { OrderStatus } from "../types";

export const ORDERS_PAGE_SIZE = 10;

export const orderKeys = {
  all: ["orders"] as const,
  lists: () => [...orderKeys.all, "list"] as const,
  list: (status?: OrderStatus) => [...orderKeys.lists(), status ?? "all"] as const,
  detail: (id: string) => [...orderKeys.all, "detail", id] as const,
};

export const useOrderQuery = (id: string, enabled = true) =>
  useQuery({
    queryKey: orderKeys.detail(id),
    queryFn: () => ordersApi.getOrder(id),
    enabled: enabled && Boolean(id),
  });

export const useInfiniteOrdersQuery = (status?: OrderStatus) =>
  useInfiniteQuery({
    queryKey: orderKeys.list(status),
    queryFn: ({ pageParam }) =>
      ordersApi.getOrders({ status, pageNumber: pageParam, pageSize: ORDERS_PAGE_SIZE }),
    initialPageParam: 1,
    getNextPageParam: (lastPage) => (lastPage.hasNextPage ? lastPage.pageNumber + 1 : undefined),
    placeholderData: keepPreviousData,
  });
