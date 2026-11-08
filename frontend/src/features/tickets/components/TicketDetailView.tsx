"use client";

import Link from "next/link";
import { QRCodeSVG } from "qrcode.react";
import { AlertCircle, ArrowLeft, Calendar, MapPin, ShieldCheck } from "lucide-react";
import { useRequireAuth } from "@/shared/hooks/useRequireAuth";
import { formatDateTime, formatMoney } from "@/shared/lib/formatters";
import { Badge } from "@/shared/ui/badge";
import { Button } from "@/shared/ui/button";
import { Card, CardContent } from "@/shared/ui/card";
import { CopyButton } from "@/shared/ui/copy-button";
import { Skeleton } from "@/shared/ui/skeleton";
import { useTicketQuery } from "../api/ticketsQueries";
import { TICKET_STATUS_UI } from "../utils/ticketStatus";

export function TicketDetailView({ ticketId }: { ticketId: string }) {
  const isAuthed = useRequireAuth();
  const { data: ticket, isLoading, isError } = useTicketQuery(ticketId, isAuthed);

  if (!isAuthed || isLoading) {
    return (
      <div className="mx-auto max-w-xl space-y-4 px-4 py-8">
        <Skeleton className="h-96 w-full" />
      </div>
    );
  }

  if (isError || !ticket) {
    return (
      <div className="mx-auto flex min-h-[50vh] max-w-lg flex-col items-center justify-center gap-3 px-4 py-16 text-center">
        <AlertCircle className="h-8 w-8 text-destructive" />
        <h1 className="text-xl font-bold text-foreground">Ticket not found</h1>
        <Button asChild size="sm">
          <Link href="/tickets">Back to my tickets</Link>
        </Button>
      </div>
    );
  }

  const statusUi = TICKET_STATUS_UI[ticket.status];
  const seatFields = [
    { label: "Section", value: ticket.sectionName },
    { label: "Tier", value: ticket.tierName },
    { label: "Row", value: ticket.rowLabel },
    { label: "Seat", value: ticket.seatNumber },
  ];

  return (
    <div className="mx-auto max-w-xl space-y-6 px-4 py-8 sm:px-6">
      <Button asChild variant="ghost" size="sm" className="gap-1.5 text-xs text-muted-foreground">
        <Link href="/tickets">
          <ArrowLeft className="h-4 w-4" />
          Back to my tickets
        </Link>
      </Button>

      <Card className="overflow-hidden rounded-lg border border-border shadow-md">
        <div className="space-y-1 bg-primary p-6 text-center text-primary-foreground">
          <Badge variant={statusUi.variant} className="text-[10px] font-bold tracking-wider uppercase">
            {statusUi.label}
          </Badge>
          <h1 className="pt-1 text-xl font-black tracking-tight sm:text-2xl">{ticket.event?.title ?? "E-Ticket"}</h1>
        </div>

        <CardContent className="space-y-6 p-6">
          <div className="grid grid-cols-2 gap-3 rounded-md border border-border bg-muted/50 p-4 text-center sm:grid-cols-4">
            {seatFields.map(({ label, value }) => (
              <div key={label}>
                <span className="block text-[10px] font-bold text-muted-foreground uppercase">{label}</span>
                <span className="text-sm font-extrabold text-foreground">{value}</span>
              </div>
            ))}
          </div>

          <div className="space-y-2 text-xs">
            {ticket.event?.eventDate && (
              <div className="flex items-center gap-2 font-semibold text-foreground">
                <Calendar className="h-4 w-4 shrink-0 text-primary" />
                <span>{formatDateTime(ticket.event.eventDate)}</span>
              </div>
            )}
            {ticket.event?.venueName && (
              <div className="flex items-center gap-2 text-muted-foreground">
                <MapPin className="h-4 w-4 shrink-0 text-primary" />
                <span>
                  {ticket.event.venueName}
                  {ticket.event.venueAddress ? `, ${ticket.event.venueAddress}` : null}
                </span>
              </div>
            )}
            <p className="text-muted-foreground">
              Price: <span className="font-semibold text-foreground">{formatMoney(ticket.unitPrice, ticket.currency)}</span>
            </p>
          </div>

          <div className="flex flex-col items-center gap-3 rounded-lg border-2 border-dashed border-border p-6">
            <div className="rounded-md border border-border/50 p-3" style={{ backgroundColor: "#ffffff" }}>
              <QRCodeSVG value={ticket.qrPayload} size={180} level="H" bgColor="#ffffff" fgColor="#000000" />
            </div>
            <div className="flex items-center gap-1">
              <span className="font-mono text-xs font-bold tracking-wider text-foreground">{ticket.ticketCode}</span>
              <CopyButton value={ticket.ticketCode} label="Copy ticket code" successMessage="Ticket code copied" />
            </div>
            <p className="inline-flex items-center gap-1.5 text-center text-[11px] text-muted-foreground">
              <ShieldCheck className="h-3.5 w-3.5 shrink-0 text-primary" />
              Present this QR pass directly on your screen at the venue gate.
            </p>
          </div>
        </CardContent>
      </Card>
    </div>
  );
}
