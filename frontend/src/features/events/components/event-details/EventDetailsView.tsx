"use client";

import { useState } from "react";
import Link from "next/link";
import { usePathname, useSearchParams } from "next/navigation";
import { AlertCircle, ArrowLeft, RefreshCw } from "lucide-react";
import { cn } from "@/shared/lib/utils";
import { Button } from "@/shared/ui/button";
import { Card } from "@/shared/ui/card";
import { useEventDetailsQuery } from "../../api/eventsQueries";
import { EVENT_STATUS, type SectionOverview } from "../../types";
import {
  formatStartingPrice,
  getSectionAvailabilityLabel,
  getSectionTierColor,
  isSectionSoldOut,
} from "../../utils/eventFormatters";
import { EventDetailsSkeleton } from "./EventDetailsSkeleton";
import { EventInfoHeader } from "./EventInfoHeader";
import { SectionSeatWorkspace } from "./SectionSeatWorkspace";
import { StadiumVenueMap } from "./StadiumVenueMap";

function getSectionRowClass(isHovered: boolean, isSoldOut: boolean): string {
  if (isSoldOut) return "cursor-not-allowed opacity-55";
  if (isHovered) return "bg-muted/60";
  return "hover:bg-muted/40";
}

function getFilterPillClass(active: boolean): string {
  return cn(
    "inline-flex items-center gap-1.5 rounded-md px-2.5 py-1 text-xs font-semibold transition-colors",
    active
      ? "bg-primary text-primary-foreground shadow-xs"
      : "border border-border bg-card text-muted-foreground hover:text-foreground"
  );
}

interface EventDetailsViewProps {
  eventId: string;
}

export function EventDetailsView({ eventId }: EventDetailsViewProps) {
  const searchParams = useSearchParams();
  const pathname = usePathname();

  const { data: event, isLoading, isError, error, refetch } = useEventDetailsQuery(eventId);

  const [priceFilterState, setPriceFilterState] = useState<{
    eventId: string;
    price: number | null;
  }>({ eventId, price: null });
  const [hoveredSectionId, setHoveredSectionId] = useState<string | null>(null);

  if (isLoading) return <EventDetailsSkeleton />;

  if (isError || !event) {
    return (
      <div className="container mx-auto flex min-h-[50vh] max-w-lg flex-col items-center justify-center px-4 py-16 text-center">
        <div className="flex h-14 w-14 items-center justify-center rounded-2xl bg-destructive/10 text-destructive">
          <AlertCircle className="h-7 w-7" />
        </div>
        <h2 className="mt-4 text-xl font-bold text-foreground">Event Not Found</h2>
        <p className="mt-2 text-xs text-muted-foreground">
          {error instanceof Error
            ? error.message
            : "The requested event does not exist or has been removed from the schedule."}
        </p>
        <div className="mt-6 flex items-center gap-3">
          <Button variant="outline" size="sm" onClick={() => refetch()} className="gap-2">
            <RefreshCw className="h-3.5 w-3.5" />
            <span>Try Again</span>
          </Button>
          <Button asChild size="sm" className="gap-2">
            <Link href="/">
              <ArrowLeft className="h-3.5 w-3.5" />
              <span>Back to Events</span>
            </Link>
          </Button>
        </div>
      </div>
    );
  }

  const priceFilter = priceFilterState.eventId === eventId ? priceFilterState.price : null;
  const setPriceFilter = (price: number | null) => setPriceFilterState({ eventId, price });

  const selectedSectionId = searchParams.get("section");
  const selectedSection = event.sections.find((s) => s.sectionId === selectedSectionId) ?? null;

  const hasPricedSections = event.sections.some((s) => s.startingPrice !== null);
  const filteredSections = event.sections.filter(
    (s) => priceFilter === null || s.startingPrice === priceFilter
  );
  const isEventUpcoming = event.status === EVENT_STATUS.Published;

  const updateSectionParam = (sectionId: string | null) => {
    const params = new URLSearchParams(searchParams.toString());
    if (sectionId) {
      params.set("section", sectionId);
    } else {
      params.delete("section");
    }
    const qs = params.toString();
    const nextUrl = qs ? `${pathname}?${qs}` : pathname;
    if (!selectedSectionId && sectionId) {
      window.history.pushState(null, "", nextUrl);
    } else {
      window.history.replaceState(null, "", nextUrl);
    }
  };

  const handleSelectSection = (section: SectionOverview) => updateSectionParam(section.sectionId);
  const handleBackToSections = () => updateSectionParam(null);

  return (
    <div className="container mx-auto max-w-7xl space-y-3 px-4 py-3 sm:px-6">
      <EventInfoHeader event={event} />

      {selectedSection ? (
        <SectionSeatWorkspace
          key={selectedSection.sectionId}
          event={event}
          section={selectedSection}
          onBack={handleBackToSections}
        />
      ) : (
        <div className="grid grid-cols-1 gap-4 lg:grid-cols-[340px_1fr] lg:items-start">
          <Card className="order-2 overflow-hidden border-border/80 bg-card shadow-sm lg:order-1 lg:sticky lg:top-4">
            <div className="space-y-2 border-b border-border/60 bg-muted/20 p-3">
              {event.ticketTiers.length > 0 && hasPricedSections && (
                <div className="flex flex-wrap items-center gap-1.5">
                  <button
                    type="button"
                    onClick={() => setPriceFilter(null)}
                    className={getFilterPillClass(priceFilter === null)}
                  >
                    All prices
                  </button>
                  {event.ticketTiers.map((tier) => {
                    const isActive = priceFilter === tier.price;
                    return (
                      <button
                        key={tier.id}
                        type="button"
                        onClick={() => setPriceFilter(isActive ? null : tier.price)}
                        className={getFilterPillClass(isActive)}
                      >
                        {tier.colorCode && (
                          <span
                            className="h-2 w-2 shrink-0 rounded-full"
                            style={{ backgroundColor: tier.colorCode }}
                            aria-hidden="true"
                          />
                        )}
                        <span>{tier.name}</span>
                        <span className="font-mono">
                          {formatStartingPrice(tier.price, event.currency)}
                        </span>
                      </button>
                    );
                  })}
                </div>
              )}

              <p className="text-xs font-semibold text-muted-foreground">
                {filteredSections.length} sections
              </p>
            </div>

            <div className="max-h-[420px] divide-y divide-border/50 overflow-y-auto lg:max-h-[calc(100vh-15.5rem)]">
              {filteredSections.length === 0 ? (
                <div className="p-8 text-center text-xs text-muted-foreground">
                  No sections match this price tier.
                </div>
              ) : (
                filteredSections.map((section) => {
                  const isHovered = hoveredSectionId === section.sectionId;
                  const soldOut = isSectionSoldOut(event.status, section.availableSeats);
                  const tierColor = getSectionTierColor(section.startingPrice, event.ticketTiers);

                  return (
                    <button
                      key={section.sectionId}
                      type="button"
                      disabled={soldOut}
                      onClick={() => !soldOut && handleSelectSection(section)}
                      onMouseEnter={() => setHoveredSectionId(section.sectionId)}
                      onMouseLeave={() => setHoveredSectionId(null)}
                      className={cn(
                        "flex w-full items-center justify-between gap-3 px-3.5 py-2.5 text-left transition-colors",
                        getSectionRowClass(isHovered, soldOut)
                      )}
                    >
                      <div className="min-w-0 flex-1 space-y-0.5">
                        <p className="truncate text-sm font-bold text-foreground">
                          {section.sectionName}
                        </p>
                        <div className="flex items-center gap-1.5 text-xs text-muted-foreground">
                          {tierColor && (
                            <span
                              className="h-2 w-2 shrink-0 rounded-full"
                              style={{ backgroundColor: tierColor }}
                              aria-hidden="true"
                            />
                          )}
                          <span>{getSectionAvailabilityLabel(isEventUpcoming, soldOut)}</span>
                        </div>
                      </div>

                      <p className="shrink-0 font-mono text-base font-black text-primary">
                        {formatStartingPrice(section.startingPrice, event.currency)}
                      </p>
                    </button>
                  );
                })
              )}
            </div>
          </Card>

          <div className="order-1 lg:order-2">
            <StadiumVenueMap
              event={event}
              priceFilter={priceFilter}
              hoveredSectionId={hoveredSectionId}
              onHoverSection={setHoveredSectionId}
              onSelectSection={handleSelectSection}
            />
          </div>
        </div>
      )}
    </div>
  );
}
