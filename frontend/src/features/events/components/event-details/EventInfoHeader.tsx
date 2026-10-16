"use client";

import { useCallback, useEffect, useState } from "react";
import Image from "next/image";
import { useQueryClient } from "@tanstack/react-query";
import { Calendar, Clock, Info, MapPin, RefreshCw, Timer } from "lucide-react";
import { Button } from "@/shared/ui/button";
import { Card } from "@/shared/ui/card";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
  DialogTrigger,
} from "@/shared/ui/dialog";
import { eventKeys } from "../../api/eventsQueries";
import { EventStatusBadge } from "../EventStatusBadge";
import { EVENT_STATUS, type EventDetails } from "../../types";
import { formatCountdown, formatEventDateTime } from "../../utils/eventFormatters";

interface SaleCountdownPillProps {
  eventId: string;
  saleStartAt: string;
  serverTime: string;
}

function SaleCountdownPill({ eventId, saleStartAt, serverTime }: SaleCountdownPillProps) {
  const queryClient = useQueryClient();
  const [remainingMs, setRemainingMs] = useState<number | null>(null);

  const refreshEvent = useCallback(() => {
    void queryClient.invalidateQueries({ queryKey: eventKeys.detail(eventId) });
  }, [queryClient, eventId]);

  useEffect(() => {
    const targetMs = Date.parse(saleStartAt);
    if (Number.isNaN(targetMs)) return;

    const parsedServer = Date.parse(serverTime);
    const serverSkewMs = Number.isNaN(parsedServer) ? 0 : parsedServer - Date.now();
    let jitterTimer: ReturnType<typeof setTimeout> | undefined;

    const update = () => {
      const left = Math.max(0, targetMs - (Date.now() + serverSkewMs));
      setRemainingMs(left);
      if (left === 0) {
        clearInterval(timer);
        jitterTimer = setTimeout(refreshEvent, 300 + Math.random() * 1200);
      }
    };

    const timer = setInterval(update, 1000);
    update();

    return () => {
      clearInterval(timer);
      clearTimeout(jitterTimer);
    };
  }, [saleStartAt, serverTime, refreshEvent]);

  if (remainingMs === null) return null;

  if (remainingMs === 0) {
    return (
      <button
        type="button"
        onClick={refreshEvent}
        className="inline-flex h-7 items-center gap-1.5 rounded-full border border-amber-500/40 bg-amber-500/10 px-2.5 text-xs font-semibold text-amber-700 transition-colors hover:bg-amber-500/20 dark:text-amber-300"
      >
        <RefreshCw className="h-3 w-3 shrink-0" />
        <span>Sale open — Refresh</span>
      </button>
    );
  }

  return (
    <div className="inline-flex h-7 items-center gap-1.5 rounded-full border border-primary/30 bg-primary/10 px-2.5 text-xs font-semibold text-primary">
      <Timer className="h-3.5 w-3.5 shrink-0" />
      <span className="font-mono tabular-nums">Opens in {formatCountdown(remainingMs)}</span>
    </div>
  );
}

interface EventInfoHeaderProps {
  event: EventDetails;
}

export function EventInfoHeader({ event }: EventInfoHeaderProps) {
  const showCountdown = event.status === EVENT_STATUS.Published && !event.isOnSale;

  return (
    <Card className="border-border/80 bg-card px-3.5 py-2 shadow-xs">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div className="flex min-w-0 flex-1 flex-wrap items-center gap-x-2.5 gap-y-1">
          <h1 className="text-sm font-black leading-snug tracking-tight text-foreground sm:text-base">
            {event.title}
          </h1>
          <EventStatusBadge status={event.status} />
          <div className="flex flex-wrap items-center gap-x-2 text-xs text-muted-foreground">
            <span className="inline-flex items-center gap-1">
              <Calendar className="h-3.5 w-3.5 shrink-0 text-primary" />
              <span>{formatEventDateTime(event.eventDate)}</span>
            </span>
            <span>•</span>
            <span className="inline-flex items-center gap-1">
              <MapPin className="h-3.5 w-3.5 shrink-0 text-primary" />
              <span>{event.venue.name}</span>
            </span>
          </div>
        </div>

        <div className="flex shrink-0 items-center gap-2">
          {showCountdown && (
            <SaleCountdownPill
              eventId={event.id}
              saleStartAt={event.saleStartAt}
              serverTime={event.serverTime}
            />
          )}

          <Dialog>
            <DialogTrigger asChild>
              <Button
                type="button"
                variant="ghost"
                size="sm"
                className="h-7 shrink-0 gap-1 px-2 text-xs font-semibold text-muted-foreground hover:text-foreground"
              >
                <Info className="h-3.5 w-3.5" />
                <span>Details</span>
              </Button>
            </DialogTrigger>

            <DialogContent className="sm:max-w-lg">
              <DialogHeader>
                <DialogTitle>{event.title}</DialogTitle>
                <DialogDescription>
                  {event.category} • {event.venue.totalCapacity.toLocaleString("en-US")} capacity
                </DialogDescription>
              </DialogHeader>

              {event.bannerUrl && (
                <div className="relative h-44 w-full overflow-hidden rounded-lg border border-border/60 bg-muted">
                  <Image
                    src={event.bannerUrl}
                    alt={event.title}
                    fill
                    sizes="(max-width: 640px) 100vw, 480px"
                    className="object-cover"
                  />
                </div>
              )}

              {event.description && (
                <p className="text-xs leading-relaxed text-muted-foreground">{event.description}</p>
              )}

              <div className="space-y-1.5 border-t border-border/60 pt-3 text-xs text-muted-foreground">
                <p className="flex items-center gap-2">
                  <MapPin className="h-3.5 w-3.5 shrink-0 text-primary" />
                  <span>
                    {event.venue.address}, {event.venue.city}
                  </span>
                </p>
                <p className="flex items-center gap-2">
                  <Clock className="h-3.5 w-3.5 shrink-0 text-primary" />
                  <span>
                    Sale window: {formatEventDateTime(event.saleStartAt)} –{" "}
                    {formatEventDateTime(event.saleEndAt)}
                  </span>
                </p>
              </div>
            </DialogContent>
          </Dialog>
        </div>
      </div>
    </Card>
  );
}
