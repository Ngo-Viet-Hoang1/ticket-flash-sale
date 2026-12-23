"use client";

import { cn } from "@/shared/lib/utils";
import { Button } from "@/shared/ui/button";
import { Card } from "@/shared/ui/card";
import { Skeleton } from "@/shared/ui/skeleton";
import { ArrowLeft, ShoppingCartIcon, Trash } from "lucide-react";
import { useMemo, useState } from "react";
import { useRouter } from "next/navigation";
import { useQueryClient } from "@tanstack/react-query";
import { toast } from "sonner";
import { ApiError, getErrorMessage } from "@/shared/api";
import { useAuthStore } from "@/shared/stores/useAuthStore";
import { useCreateOrderMutation } from "@/features/orders/api/ordersMutations";
import { eventKeys, useSectionSeatsQuery } from "../../api/eventsQueries";
import { getSectionPlacement, type StadiumZone } from "../../config/stadiumLayout";
import { EVENT_STATUS, SEAT_STATUS, type EventDetails, type SeatItem, type SectionOverview } from "../../types";
import { formatStartingPrice } from "../../utils/eventFormatters";
import { SeatViewPreviewCard } from "../stadium-view";

const MAX_SEATS_PER_USER = 4;

type SeatVisualState = "available" | "selected" | "held" | "sold";

const SEAT_BASE_CLASS =
  "flex h-6 w-6 sm:h-[26px] sm:w-[26px] items-center justify-center rounded-[5px] text-[10px] font-semibold transition-all";

const SEAT_UI: Record<SeatVisualState, { label: string; swatch: string; interactive?: string }> = {
  available: {
    label: "Available",
    swatch: "border border-emerald-500/50 bg-emerald-500/15 text-emerald-800 dark:text-emerald-200",
    interactive: "hover:border-primary hover:bg-primary hover:text-primary-foreground",
  },
  selected: {
    label: "Selected",
    swatch: "bg-primary text-primary-foreground",
    interactive: "scale-105 shadow-sm ring-2 ring-primary/40",
  },
  held: {
    label: "Held (5m)",
    swatch: "border border-amber-500/45 bg-amber-500/25 text-amber-800 dark:text-amber-300",
    interactive: "cursor-not-allowed",
  },
  sold: {
    label: "Sold",
    swatch: "border border-slate-300/80 bg-slate-200/90 text-slate-400 dark:border-slate-700/80 dark:bg-slate-800/90 dark:text-slate-500",
    interactive: "cursor-not-allowed",
  },
};

// prettier-ignore
const MINI_GRID: (StadiumZone | "PITCH")[] = [
  "NW", "N", "NE",
  "W", "PITCH", "E",
  "SW", "S", "SE",
];

function getMiniCellClass(cell: StadiumZone | "PITCH", activeZone: StadiumZone): string {
  if (cell === "PITCH") return "bg-emerald-600/80";
  if (cell === activeZone) return "bg-primary";
  return "bg-muted-foreground/20";
}

function getSeatVisualState(seat: SeatItem, isSelected: boolean): SeatVisualState {
  if (isSelected) return "selected";
  if (seat.status === SEAT_STATUS.Available) return "available";
  if (seat.status === SEAT_STATUS.Held) return "held";
  return "sold";
}

function getSaleClosedMessage(status: EventDetails["status"]): string {
  if (status === EVENT_STATUS.Published) {
    return "Flash Sale has not started yet. Seat selection opens when the countdown reaches zero.";
  }
  if (status === EVENT_STATUS.SoldOut) {
    return "This event is sold out. No seats are available for reservation.";
  }
  return "Ticket sales for this event have closed.";
}

function groupSeatsByRow(seats: SeatItem[]): [string, SeatItem[]][] {
  const grouped = new Map<string, SeatItem[]>();
  for (const seat of seats) {
    const list = grouped.get(seat.row) ?? [];
    list.push(seat);
    grouped.set(seat.row, list);
  }
  return Array.from(grouped.entries());
}

interface SectionSeatWorkspaceProps {
  event: EventDetails;
  section: SectionOverview;
  onBack: () => void;
}

export function SectionSeatWorkspace({ event, section, onBack }: SectionSeatWorkspaceProps) {
  const [selectedSeatIds, setSelectedSeatIds] = useState<string[]>([]);

  const router = useRouter();
  const queryClient = useQueryClient();
  const user = useAuthStore((s) => s.user);
  const createOrder = useCreateOrderMutation();

  const { data: seatMap, isLoading, isError } = useSectionSeatsQuery(event.id, section.sectionId);
  const selectedSet = new Set(selectedSeatIds);

  const selectedSeats = (seatMap?.seats ?? []).filter(
    (s) => selectedSet.has(s.id) && s.status === SEAT_STATUS.Available,
  );

  const handleContinueToCheckout = () => {
    if (!user) {
      const returnPath = `/events/${event.id}?section=${section.sectionId}`;
      router.push(`/login?redirect=${encodeURIComponent(returnPath)}`);
      return;
    }

    const seatIdsToOrder = selectedSeats.map((s) => s.id);
    if (seatIdsToOrder.length === 0) {
      toast.error("Selected seats are no longer available. Please pick new seats.");
      setSelectedSeatIds([]);
      return;
    }

    createOrder.mutate(
      { eventId: event.id, eventSeatIds: seatIdsToOrder },
      {
        onSuccess: (order) => router.push(`/checkout/${order.orderId}`),
        onError: (error) => {
          if (error instanceof ApiError && error.code === "Seat.Conflict") {
            setSelectedSeatIds([]);
            toast.error("Some seats were just taken by another buyer. Please pick different seats.");
            void queryClient.invalidateQueries({
              queryKey: eventKeys.sectionSeats(event.id, section.sectionId),
            });
            void queryClient.invalidateQueries({ queryKey: eventKeys.detail(event.id) });
            return;
          }
          if (error instanceof ApiError && error.code === "Order.SeatQuotaExceeded") {
            toast.error(`You can hold at most ${MAX_SEATS_PER_USER} seats per event.`);
            return;
          }
          toast.error(getErrorMessage(error, "Unable to create your order."));
        },
      },
    );
  };

  const toggleSeat = (seat: SeatItem) => {
    if (!event.isOnSale || seat.status !== SEAT_STATUS.Available) return;
    if (selectedSet.has(seat.id)) {
      setSelectedSeatIds((prev) => prev.filter((id) => id !== seat.id));
      return;
    }
    if (selectedSeatIds.length >= MAX_SEATS_PER_USER) {
      toast.warning(`Maximum ${MAX_SEATS_PER_USER} seats allowed per user.`);
      return;
    }
    setSelectedSeatIds((prev) => [...prev, seat.id]);
  };

  const rows = useMemo(() => (seatMap?.seats ? groupSeatsByRow(seatMap.seats) : []), [seatMap]);
  const totalPrice = selectedSeats.reduce((sum, s) => sum + s.price, 0);
  const placement = getSectionPlacement(section.sectionName);

  const renderSeat = (seat: SeatItem) => {
    const isAvailable = seat.status === SEAT_STATUS.Available;
    const state = getSeatVisualState(seat, selectedSet.has(seat.id));
    return (
      <button
        key={seat.id}
        type="button"
        disabled={!event.isOnSale || !isAvailable}
        onClick={() => toggleSeat(seat)}
        title={`Row ${seat.row} Seat ${seat.number} • ${formatStartingPrice(seat.price, event.currency)} • ${seat.status}`}
        aria-label={`Row ${seat.row} Seat ${seat.number}, ${seat.status}`}
        className={cn(SEAT_BASE_CLASS, SEAT_UI[state].swatch, SEAT_UI[state].interactive)}
      >
        {seat.number}
      </button>
    );
  };

  const renderSeatGrid = () => {
    if (isLoading) return <Skeleton className="h-126 w-full rounded-lg" />;
    if (isError || !seatMap) {
      return <p className="py-16 text-center text-xs text-muted-foreground">Unable to load seats for this section.</p>;
    }
    if (rows.length === 0) {
      return (
        <p className="py-16 text-center text-xs text-muted-foreground">
          Seat inventory has not been generated for this upcoming event yet.
        </p>
      );
    }

    return (
      <div className="min-h-126 w-full overflow-x-auto pt-2 pb-1">
        <div className="mx-auto flex w-fit flex-col gap-1.5 px-1">
          {rows.map(([rowLabel, seats]) => (
            <div key={rowLabel} className="flex items-center justify-start gap-2">
              <span className="w-5 shrink-0 text-center font-mono text-xs font-bold text-muted-foreground">{rowLabel}</span>
              <div className="flex items-center gap-1.5">{seats.map(renderSeat)}</div>
              <span className="w-5 shrink-0 text-center font-mono text-xs font-bold text-muted-foreground">{rowLabel}</span>
            </div>
          ))}
        </div>
      </div>
    );
  };

  const renderSelectedSeats = () => {
    if (!event.isOnSale) {
      return (
        <div className="rounded-lg border border-border/60 bg-muted/30 px-3 py-2.5 text-xs text-muted-foreground">
          {getSaleClosedMessage(event.status)}
        </div>
      );
    }
    if (selectedSeats.length === 0) {
      return (
        <div className="rounded-lg border border-dashed border-border/80 bg-muted/15 px-3 py-3 text-center text-xs text-muted-foreground">
          Click green seats to select up to {MAX_SEATS_PER_USER} tickets
        </div>
      );
    }

    return (
      <div className="grid grid-cols-2 gap-2 rounded-lg border border-dashed border-border/80 bg-muted/15 p-1">
        {selectedSeats.map((s) => (
          <div
            key={s.id}
            className="flex items-center justify-between gap-2 rounded-lg border border-border/70 bg-muted/40 px-2.5 py-2"
          >
            <div className="flex min-w-0 items-center gap-2">
              <span className="font-mono text-xs font-bold text-foreground">Seat {s.row}-{s.number}</span>
              <span className="truncate font-mono text-xs text-muted-foreground">
                {formatStartingPrice(s.price, event.currency)}
              </span>
            </div>
            <button
              type="button"
              onClick={() => toggleSeat(s)}
              className="shrink-0 text-muted-foreground transition-colors hover:text-destructive"
              aria-label={`Remove Row ${s.row} Seat ${s.number}`}
            >
              <Trash className="h-3.5 w-3.5" />
            </button>
          </div>
        ))}
      </div>
    );
  };

  return (
    <div className="grid grid-cols-1 gap-4 lg:grid-cols-[340px_1fr] lg:items-start">
      <Card className="order-2 space-y-3.5 border-border/80 bg-card p-4 shadow-sm lg:order-1 lg:sticky lg:top-4">
        <Button
          type="button"
          variant="outline"
          size="sm"
          onClick={onBack}
          className="w-full justify-center gap-1.5 text-xs shadow-2xs"
        >
          <ArrowLeft className="h-3.5 w-3.5" />
          <span>Change Section (Map)</span>
        </Button>

        <div className="flex items-center gap-2.5 rounded-lg border border-border/60 bg-muted/25 px-2.5 py-2">
          <div className="grid shrink-0 grid-cols-[10px_22px_10px] grid-rows-[8px_14px_8px] gap-[2px]" aria-hidden="true">
            {MINI_GRID.map((cell) => (
              <span key={cell} className={cn("rounded-[1.5px]", getMiniCellClass(cell, placement.zone))} />
            ))}
          </div>
          <span className="text-[11px] font-semibold text-muted-foreground">{placement.label}</span>
        </div>

        <SeatViewPreviewCard
          sectionName={section.sectionName}
          eventTitle={event.title}
          venueName={event.venue.name}
        />

        <div className="space-y-2">
          <p className="text-xs font-semibold text-foreground">
            Your Seats ({selectedSeats.length}/{MAX_SEATS_PER_USER})
          </p>
          {renderSelectedSeats()}
        </div>

        <div className="space-y-2.5 border-t border-border/60 pt-3">
          <div className="flex items-center justify-between text-xs">
            <span className="font-semibold text-muted-foreground">Total {selectedSeats.length} seat(s)</span>
            <span className="font-mono text-base font-black text-primary">
              {formatStartingPrice(totalPrice, event.currency)}
            </span>
          </div>

          <p className="text-[11px] text-muted-foreground">
            <span className="text-red-500">(*) </span> Seats are reserved for 5 minutes at checkout
          </p>

          <Button
            type="button"
            disabled={!event.isOnSale || selectedSeats.length === 0 || createOrder.isPending}
            onClick={handleContinueToCheckout}
            className="w-full gap-1.5 bg-amber-400 text-xs font-bold text-slate-950 shadow-xs hover:bg-amber-300"
          >
            <ShoppingCartIcon className="h-3.5 w-3.5" />
            <span>{createOrder.isPending ? "Reserving seats..." : "Continue to Checkout"}</span>
          </Button>
        </div>
      </Card>

      <Card className="order-1 space-y-3 overflow-hidden border-border/80 bg-card p-4 shadow-sm lg:order-2">
        <div className="flex items-center justify-between gap-2 border-b border-border/60 pb-2.5">
          <h2 className="truncate text-sm font-black text-foreground sm:text-base">{section.sectionName}</h2>
          <span className="shrink-0 font-mono text-sm font-black text-primary">
            {formatStartingPrice(section.startingPrice, event.currency)}
          </span>
        </div>

        <div>
          <div className="mx-auto mb-2.5 w-full max-w-[560px] rounded-md border border-emerald-500/30 bg-emerald-500/10 py-1 text-center text-[11px] font-bold uppercase tracking-widest text-emerald-700 dark:text-emerald-300">
            ▲ Front of Section — Pitch Side (Row A) ▲
          </div>

          {renderSeatGrid()}

          <div className="mt-3 flex flex-wrap items-center justify-center gap-5 border-t border-border/50 pt-2.5 text-[11px] text-muted-foreground">
            {Object.values(SEAT_UI).map(({ label, swatch }) => (
              <span key={label} className="inline-flex items-center gap-1.5">
                <span className={cn("inline-block h-3.5 w-3.5 rounded-[4px]", swatch)} aria-hidden="true" />
                {label}
              </span>
            ))}
          </div>
        </div>
      </Card>
    </div>
  );
}
