import { keepPreviousData, useInfiniteQuery, useQuery } from "@tanstack/react-query";
import { ticketsApi } from "./ticketsApi";

export const TICKETS_PAGE_SIZE = 10;

export const ticketKeys = {
  all: ["tickets"] as const,
  list: (filters: { orderId?: string }) =>
    [...ticketKeys.all, "list", filters] as const,
  detail: (id: string) => [...ticketKeys.all, "detail", id] as const,
};

export const useInfiniteTicketsQuery = () =>
  useInfiniteQuery({
    queryKey: ticketKeys.list({}),
    queryFn: ({ pageParam }) =>
      ticketsApi.getTickets({ pageNumber: pageParam, pageSize: TICKETS_PAGE_SIZE }),
    initialPageParam: 1,
    getNextPageParam: (lastPage) => (lastPage.hasNextPage ? lastPage.pageNumber + 1 : undefined),
    placeholderData: keepPreviousData,
  });

export const useOrderTicketsQuery = (orderId: string, enabled = true) =>
  useQuery({
    queryKey: ticketKeys.list({ orderId }),
    queryFn: () => ticketsApi.getTickets({ orderId, pageNumber: 1, pageSize: 20 }),
    enabled: enabled && Boolean(orderId),
  });

export const useTicketQuery = (id: string, enabled = true) =>
  useQuery({
    queryKey: ticketKeys.detail(id),
    queryFn: () => ticketsApi.getTicket(id),
    enabled: enabled && Boolean(id),
  });
