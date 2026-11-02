export type TicketStatus = "Issued" | "Used" | "Voided";

export const TICKET_STATUSES: TicketStatus[] = ["Issued", "Used", "Voided"];

export interface TicketSummaryResponse {
  ticketId: string;
  orderId: string;
  eventId: string;
  eventTitle?: string | null;
  eventDate?: string | null;
  venueName?: string | null;
  ticketCode: string;
  status: TicketStatus;
  sectionName: string;
  seatLabel: string;
  tierName: string;
  unitPrice: number;
  currency: string;
  createdAt: string;
}

export interface TicketDetailsResponse extends TicketSummaryResponse {
  venueAddress?: string | null;
  rowLabel: string;
  seatNumber: number;
  qrPayload: string;
  checkedInAt?: string | null;
}

export interface TicketsQueryParams {
  pageNumber?: number;
  pageSize?: number;
  eventId?: string;
  orderId?: string;
  status?: TicketStatus;
}
