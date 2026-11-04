import type { BadgeProps } from "@/shared/ui/badge";
import type { TicketStatus } from "../types";

export const TICKET_STATUS_UI: Record<
  TicketStatus,
  { label: string; variant: NonNullable<BadgeProps["variant"]> }
> = {
  Issued: { label: "Active", variant: "success" },
  Used: { label: "Used", variant: "secondary" },
  Voided: { label: "Voided", variant: "destructive" },
};
