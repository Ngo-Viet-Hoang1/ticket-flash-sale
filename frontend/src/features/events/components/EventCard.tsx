"use client";

import { useState } from "react";
import Link from "next/link";
import Image from "next/image";
import { ArrowRight, MapPin, Ticket } from "lucide-react";
import { cn } from "@/shared/lib/utils";
import { Button, buttonVariants } from "@/shared/ui/button";
import { EventStatusBadge } from "./EventStatusBadge";
import { formatEventDateParts, formatStartingPrice } from "../utils/eventFormatters";
import { EVENT_STATUS_CONFIG } from "../config/eventStatusConfig";
import { EVENT_STATUS, type EventSummary } from "../types";

interface EventCardProps {
  event: EventSummary;
}

export function EventCard({ event }: EventCardProps) {
  const [failedSrc, setFailedSrc] = useState<string | null>(null);
  const showImage = Boolean(event.bannerUrl && failedSrc !== event.bannerUrl);
  const { month, day, dayOfWeek, timeString } = formatEventDateParts(event.eventDate);
  const formattedPrice = formatStartingPrice(event.startingPrice, event.currency);
  const statusConfig = EVENT_STATUS_CONFIG[event.status];
  const isOnSale = event.status === EVENT_STATUS.OnSale;
  const isNavigable = Boolean(statusConfig?.isNavigable);

  return (
    <article
      className={cn(
        "group relative flex flex-col items-start justify-between gap-4 overflow-hidden rounded-lg border border-border bg-card p-4 shadow-2xs transition-all sm:p-5 md:flex-row md:items-center",
        isNavigable && "hover:border-primary/40 hover:shadow-md focus-within:ring-2 focus-within:ring-primary",
        isOnSale && "border-l-4 border-l-emerald-500",
        statusConfig?.isConcluded && "bg-muted/20 opacity-75",
      )}
    >
      <div className="flex w-full min-w-0 flex-1 items-center gap-3.5 sm:gap-4">
        <div
          aria-hidden="true"
          className="flex w-14 shrink-0 flex-col overflow-hidden rounded-md border border-border bg-muted/60 text-center shadow-2xs transition-transform group-hover:scale-105"
        >
          <span className="pt-1 text-[10px] font-bold uppercase tracking-wider text-muted-foreground">
            {month}
          </span>
          <span className="pb-1 text-xl font-extrabold leading-tight text-primary">{day}</span>
          <span className="bg-primary py-0.5 text-[10px] font-bold text-primary-foreground">
            {dayOfWeek}
          </span>
        </div>

        <div
          aria-hidden="true"
          className="relative hidden h-16 w-24 shrink-0 items-center justify-center overflow-hidden rounded-lg border border-border/60 bg-muted text-muted-foreground sm:flex lg:hidden xl:flex"
        >
          <Ticket className="h-5 w-5" />
          {showImage && event.bannerUrl && (
            <Image
              src={event.bannerUrl}
              alt={event.title}
              fill
              sizes="96px"
              className="object-cover transition-transform duration-300 group-hover:scale-105"
              onError={() => setFailedSrc(event.bannerUrl ?? null)}
            />
          )}
        </div>

        <div className="min-w-0 flex-1 space-y-1">
          <div className="flex flex-wrap items-center gap-1.5 sm:gap-2">
            {timeString && (
              <>
                <span className="text-xs font-semibold text-primary">{timeString}</span>
                <span className="text-border">•</span>
              </>
            )}
            <EventStatusBadge status={event.status} saleStartAt={event.saleStartAt} />
            {event.category && (
              <span className="rounded-md border border-border/60 bg-muted/50 px-1.5 py-0.5 text-[10px] font-medium text-muted-foreground">
                {event.category}
              </span>
            )}
          </div>

          <h3 className="line-clamp-2 break-words text-base font-bold text-foreground sm:text-lg">
            {isNavigable ? (
              <Link
                href={`/events/${event.id}`}
                prefetch={false}
                className="rounded-xs transition-colors hover:text-primary focus-visible:outline-hidden after:absolute after:inset-0 after:content-['']"
              >
                {event.title}
              </Link>
            ) : (
              event.title
            )}
          </h3>

          <div className="flex min-w-0 items-center gap-1.5 text-xs text-muted-foreground">
            <MapPin className="h-3.5 w-3.5 shrink-0 text-primary" />
            <span className="truncate">
              {event.venue?.name || "Chaotic Star Sea National Stadium"}
              {event.venue?.city ? ` • ${event.venue.city}` : ""}
            </span>
          </div>
        </div>
      </div>

      <div className="flex w-full shrink-0 items-center justify-between gap-3 border-t border-border/70 pt-3 sm:gap-4 md:w-auto md:justify-end md:border-t-0 md:pt-0">
        <div className="shrink-0 text-left md:text-right">
          <span className="block text-[11px] font-medium text-muted-foreground">From</span>
          <span className="text-lg font-black text-foreground">{formattedPrice}</span>
        </div>

        {isNavigable && statusConfig ? (
          <span
            aria-hidden="true"
            className={cn(
              buttonVariants({ variant: statusConfig.buttonVariant, size: "sm" }),
              "pointer-events-none h-9 shrink-0 whitespace-nowrap px-3.5 text-xs font-semibold",
              isOnSale && "bg-amber-400 font-bold text-slate-950 shadow-xs group-hover:bg-amber-300",
            )}
          >
            {statusConfig.buttonLabel}
            <ArrowRight className="ml-1 h-3.5 w-3.5" />
          </span>
        ) : (
          <Button
            type="button"
            variant={statusConfig?.buttonVariant ?? "outline"}
            size="sm"
            disabled
            className="h-9 shrink-0 cursor-not-allowed whitespace-nowrap px-3.5 text-xs font-medium"
          >
            {statusConfig?.buttonLabel ?? event.status}
          </Button>
        )}
      </div>
    </article>
  );
}
