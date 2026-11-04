"use client";

import { Suspense } from "react";
import Link from "next/link";
import { usePathname, useSearchParams } from "next/navigation";
import { Calendar, MapPin, QrCode } from "lucide-react";
import { cn } from "@/shared/lib/utils";
import { useRequireAuth } from "@/shared/hooks/useRequireAuth";
import { formatDateTime, formatMoney } from "@/shared/lib/formatters";
import { Badge } from "@/shared/ui/badge";
import { Button } from "@/shared/ui/button";
import { Card } from "@/shared/ui/card";
import { Skeleton } from "@/shared/ui/skeleton";
import { useInfiniteTicketsQuery } from "../api/ticketsQueries";
import { TICKET_STATUSES, type TicketStatus, type TicketSummaryResponse } from "../types";
import { TICKET_STATUS_UI } from "../utils/ticketStatus";

interface EventTicketGroup {
  eventId: string;
  eventTitle: string;
  eventDate?: string | null;
  venueName?: string | null;
  items: TicketSummaryResponse[];
}

function groupTicketsByEvent(tickets: TicketSummaryResponse[]): EventTicketGroup[] {
  const groups = new Map<string, EventTicketGroup>();
  for (const ticket of tickets) {
    const existing = groups.get(ticket.eventId);
    if (existing) {
      existing.items.push(ticket);
      continue;
    }
    groups.set(ticket.eventId, {
      eventId: ticket.eventId,
      eventTitle: ticket.eventTitle ?? "Event",
      eventDate: ticket.eventDate,
      venueName: ticket.venueName,
      items: [ticket],
    });
  }
  return Array.from(groups.values());
}

function TicketsList() {
  const searchParams = useSearchParams();
  const pathname = usePathname();
  const status = TICKET_STATUSES.find((s) => s === searchParams.get("status"));
  const orderId = searchParams.get("orderId") ?? undefined;
  const { data, isLoading, isError, refetch, fetchNextPage, hasNextPage, isFetchingNextPage } =
    useInfiniteTicketsQuery({ orderId, status });

  const updateParam = (key: string, value: string | undefined) => {
    const params = new URLSearchParams(searchParams.toString());
    if (value) params.set(key, value);
    else params.delete(key);
    const qs = params.toString();
    window.history.replaceState(null, "", qs ? `${pathname}?${qs}` : pathname);
  };

  const tickets = data?.pages.flatMap((p) => p.items) ?? [];
  const groups = groupTicketsByEvent(tickets);

  const renderBody = () => {
    if (isLoading) return <Skeleton className="h-40 w-full" />;
    if (isError) {
      return (
        <div className="space-y-2 py-12 text-center text-xs text-muted-foreground">
          <p>Unable to load your tickets.</p>
          <Button size="sm" variant="outline" onClick={() => void refetch()}>
            Try again
          </Button>
        </div>
      );
    }
    if (tickets.length === 0) {
      return (
        <div className="space-y-2 py-12 text-center text-xs text-muted-foreground">
          <p>No tickets found.</p>
          <Button asChild size="sm">
            <Link href="/">Browse events</Link>
          </Button>
        </div>
      );
    }
    return (
      <div className="space-y-4">
        {groups.map((group) => (
          <Card key={group.eventId} className="overflow-hidden border-border bg-card">
            <div className="border-b border-border/70 bg-muted/30 px-4 py-3">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <h2 className="text-base font-bold text-foreground">{group.eventTitle}</h2>
                <span className="text-xs font-semibold text-muted-foreground">
                  {group.items.length} pass(es)
                </span>
              </div>
              <div className="mt-1 flex flex-wrap items-center gap-x-4 gap-y-1 text-xs text-muted-foreground">
                {group.eventDate && (
                  <span className="inline-flex items-center gap-1">
                    <Calendar className="h-3.5 w-3.5 text-primary" />
                    {formatDateTime(group.eventDate)}
                  </span>
                )}
                {group.venueName && (
                  <span className="inline-flex items-center gap-1">
                    <MapPin className="h-3.5 w-3.5 text-primary" />
                    {group.venueName}
                  </span>
                )}
              </div>
            </div>

            <ul className="divide-y divide-border/60">
              {group.items.map((ticket) => (
                <li
                  key={ticket.ticketId}
                  className="flex flex-col justify-between gap-3 px-4 py-3 sm:flex-row sm:items-center"
                >
                  <div className="space-y-1">
                    <div className="flex flex-wrap items-center gap-2">
                      <Badge variant={TICKET_STATUS_UI[ticket.status].variant}>
                        {TICKET_STATUS_UI[ticket.status].label}
                      </Badge>
                      <span className="font-mono text-xs font-semibold text-foreground">
                        {ticket.sectionName} · Seat {ticket.seatLabel}
                      </span>
                    </div>
                    <p className="text-xs text-muted-foreground">
                      {ticket.tierName} · {formatMoney(ticket.unitPrice, ticket.currency)} ·{" "}
                      <span className="font-mono">{ticket.ticketCode}</span>
                    </p>
                  </div>
                  <Button asChild size="sm" className="gap-1.5 text-xs font-semibold">
                    <Link href={`/tickets/${ticket.ticketId}`} prefetch={false}>
                      <QrCode className="h-3.5 w-3.5" />
                      View QR Pass
                    </Link>
                  </Button>
                </li>
              ))}
            </ul>
          </Card>
        ))}
        {hasNextPage && (
          <div className="flex justify-center pt-2">
            <Button variant="outline" onClick={() => void fetchNextPage()} disabled={isFetchingNextPage}>
              {isFetchingNextPage ? "Loading..." : "Load More"}
            </Button>
          </div>
        )}
      </div>
    );
  };

  const statusOptions: (TicketStatus | undefined)[] = [undefined, ...TICKET_STATUSES];

  return (
    <div className="space-y-4">
      {orderId && (
        <div className="flex flex-wrap items-center justify-between gap-2 rounded-md border border-border bg-muted/30 px-3 py-2 text-xs">
          <span className="text-foreground">Showing tickets from your selected order.</span>
          <Button variant="ghost" size="sm" onClick={() => updateParam("orderId", undefined)} className="h-7 text-xs">
            View all tickets
          </Button>
        </div>
      )}

      <div className="flex flex-wrap items-center gap-1.5">
        {statusOptions.map((s) => (
          <button
            key={s ?? "all"}
            type="button"
            onClick={() => updateParam("status", s)}
            className={cn(
              "rounded-md px-2.5 py-1 text-xs font-semibold transition-colors",
              s === status
                ? "bg-primary text-primary-foreground shadow-xs"
                : "border border-border bg-card text-muted-foreground hover:text-foreground",
            )}
          >
            {s ? TICKET_STATUS_UI[s].label : "All"}
          </button>
        ))}
      </div>
      {renderBody()}
    </div>
  );
}

export function MyTicketsView() {
  const isAuthed = useRequireAuth();

  return (
    <div className="mx-auto max-w-3xl space-y-4 px-4 py-8 sm:px-6">
      <h1 className="text-2xl font-extrabold tracking-tight text-foreground">My Tickets</h1>
      {isAuthed ? (
        <Suspense fallback={<Skeleton className="h-40 w-full" />}>
          <TicketsList />
        </Suspense>
      ) : (
        <Skeleton className="h-40 w-full" />
      )}
    </div>
  );
}
