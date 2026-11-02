import { EVENT_STATUS, type EventStatus, type TicketTierDetails } from "../types";

export interface FormattedDateParts {
  month: string;
  day: string;
  dayOfWeek: string;
  timeString: string;
}

export function formatEventDateParts(dateString: string): FormattedDateParts {
  const dateObj = new Date(dateString);
  if (Number.isNaN(dateObj.getTime())) {
    return {
      month: "TBD",
      day: "--",
      dayOfWeek: "",
      timeString: "",
    };
  }

  return {
    month: dateObj.toLocaleDateString("en-US", { month: "short" }).toUpperCase(),
    day: dateObj.toLocaleDateString("en-US", { day: "2-digit" }),
    dayOfWeek: dateObj.toLocaleDateString("en-US", { weekday: "short" }),
    timeString: dateObj.toLocaleTimeString("en-US", {
      hour: "2-digit",
      minute: "2-digit",
      hour12: false,
    }),
  };
}

export function formatStartingPrice(
  price: number | null | undefined,
  currency: string = "USD"
): string {
  if (price == null) {
    return "TBA";
  }

  if (currency.toUpperCase() === "USD") {
    return `$${Math.round(price)}`;
  }

  return `${new Intl.NumberFormat("en-US").format(price)} ${currency}`;
}

export function formatSaleCountdown(
  saleStartAt: string | null | undefined,
  status: EventStatus
): string | null {
  if (status !== EVENT_STATUS.Published || !saleStartAt) {
    return null;
  }

  const startDate = new Date(saleStartAt);
  if (Number.isNaN(startDate.getTime())) {
    return null;
  }

  const diffMs = startDate.getTime() - Date.now();
  if (diffMs <= 0) {
    return "Sale opens soon";
  }

  const diffHours = Math.floor(diffMs / (1000 * 60 * 60));
  const diffDays = Math.floor(diffHours / 24);

  if (diffHours < 1) {
    return `Sale starts in ${Math.floor(diffMs / (1000 * 60))}m`;
  }
  if (diffHours < 24) {
    return `Sale starts in ${diffHours}h`;
  }
  if (diffDays <= 7) {
    return `Sale starts in ${diffDays}d`;
  }

  return `Sale on ${startDate.toLocaleDateString("en-US", {
    month: "short",
    day: "numeric",
  })}`;
}

export function isSectionSoldOut(eventStatus: EventStatus, availableSeats: number): boolean {
  return (
    eventStatus === EVENT_STATUS.SoldOut ||
    (eventStatus !== EVENT_STATUS.Published && availableSeats === 0)
  );
}

export function getSectionTierColor(
  startingPrice: number | null,
  ticketTiers: TicketTierDetails[]
): string | null {
  if (startingPrice === null) return null;
  return ticketTiers.find((t) => t.price === startingPrice)?.colorCode ?? null;
}

export function getSectionAvailabilityLabel(isUpcoming: boolean, isSoldOut: boolean): string {
  if (isSoldOut) return "Sold Out";
  if (isUpcoming) return "Upcoming";
  return "Available";
}
