import { api, type SliceList } from "@/shared/api";
import type { TicketDetailsResponse, TicketStatus, TicketSummaryResponse } from "../types";

export const ticketsApi = {
  getTickets: (params: {
    orderId?: string;
    status?: TicketStatus;
    pageNumber: number;
    pageSize: number;
  }) => api.get<SliceList<TicketSummaryResponse>>("/v1/tickets", { params }),
  getTicket: (id: string) => api.get<TicketDetailsResponse>(`/v1/tickets/${id}`),
};
