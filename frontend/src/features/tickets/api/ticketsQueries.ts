import { keepPreviousData, useInfiniteQuery, useQuery } from "@tanstack/react-query";
import { ticketsApi } from "./ticketsApi";
import type { TicketStatus } from "../types";

export const TICKETS_PAGE_SIZE = 10;

export const ticketKeys = {
  all: ["tickets"] as const,
  list: (filters: { orderId?: string; status?: TicketStatus }) =>
    [...ticketKeys.all, "list", filters] as const,
  detail: (id: string) => [...ticketKeys.all, "detail", id] as const,
};

export const useInfiniteTicketsQuery = (filters: { orderId?: string; status?: TicketStatus }) =>
  useInfiniteQuery({
    queryKey: ticketKeys.list(filters),
    queryFn: ({ pageParam }) =>
      ticketsApi.getTickets({ ...filters, pageNumber: pageParam, pageSize: TICKETS_PAGE_SIZE }),
    initialPageParam: 1,
    getNextPageParam: (lastPage) => (lastPage.hasNextPage ? lastPage.pageNumber + 1 : undefined),
    placeholderData: keepPreviousData,
  });

export const useTicketQuery = (id: string, enabled = true) =>
  useQuery({
    queryKey: ticketKeys.detail(id),
    queryFn: () => ticketsApi.getTicket(id),
    enabled: enabled && Boolean(id),
  });
