import type { components } from "@/shared/api/schema";
import type { PaginationParams } from "@/shared/api/types";

export type EventStatus = components["schemas"]["EventStatus"];
export type EventCategory = components["schemas"]["EventCategory"];
export type EventSeatStatus = components["schemas"]["EventSeatStatus"];

export const EVENT_STATUS = {
  Draft: "Draft",
  Published: "Published",
  OnSale: "OnSale",
  SoldOut: "SoldOut",
  Ended: "Ended",
  Cancelled: "Cancelled",
} as const satisfies Record<EventStatus, EventStatus>;

export const EVENT_CATEGORY = {
  Concert: "Concert",
  Sports: "Sports",
  Symphony: "Symphony",
  Esports: "Esports",
  Festival: "Festival",
} as const satisfies Record<EventCategory, EventCategory>;

export const SEAT_STATUS = {
  Available: "Available",
  Held: "Held",
  Sold: "Sold",
} as const satisfies Record<EventSeatStatus, EventSeatStatus>;

export type VenueSummary = components["schemas"]["VenueSummaryDto"];
export type EventSummary = components["schemas"]["EventSummaryDto"];
export type VenueDetails = components["schemas"]["VenueDetailsDto"];
export type TicketTierDetails = components["schemas"]["TicketTierDetailsDto"];
export type SectionOverview = components["schemas"]["SectionOverviewDto"];
export type EventDetails = components["schemas"]["EventDetailsDto"];
export type SeatItem = components["schemas"]["SeatItemDto"];
export type SectionSeatMap = components["schemas"]["SectionSeatMapDto"];
export type EventsSlice = components["schemas"]["SliceResultOfEventSummaryDto"];

export const ALL_CATEGORY = "ALL" as const;
export type EventCategoryFilter = typeof ALL_CATEGORY | EventCategory;

export const ALL_STATUS = "ALL" as const;
export type EventCatalogFilter =
  | typeof ALL_STATUS
  | typeof EVENT_STATUS.OnSale
  | typeof EVENT_STATUS.Published
  | typeof EVENT_STATUS.SoldOut
  | typeof EVENT_STATUS.Ended;

export type EventSortOption = "featured" | "date_asc" | "date_desc";
export const DEFAULT_SORT: EventSortOption = "featured";

export interface EventsQueryParams extends PaginationParams {
  search?: string;
  status?: EventStatus;
  category?: EventCategory;
  fromDate?: string;
  toDate?: string;
  includePast?: boolean;
  sortBy?: EventSortOption;
}
