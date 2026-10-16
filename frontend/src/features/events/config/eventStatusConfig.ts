import {
  ALL_CATEGORY,
  ALL_STATUS,
  EVENT_CATEGORY,
  EVENT_STATUS,
  type EventCatalogFilter,
  type EventCategoryFilter,
  type EventSortOption,
  type EventStatus,
} from "../types";

export const EVENT_CATEGORIES: { label: string; value: EventCategoryFilter }[] = [
  { label: "All Events", value: ALL_CATEGORY },
  { label: "Concerts", value: EVENT_CATEGORY.Concert },
  { label: "Sports Derby", value: EVENT_CATEGORY.Sports },
  { label: "Symphony & Arts", value: EVENT_CATEGORY.Symphony },
  { label: "Esports", value: EVENT_CATEGORY.Esports },
  { label: "Festivals", value: EVENT_CATEGORY.Festival },
];

export const EVENT_STATUS_FILTERS: { label: string; value: EventCatalogFilter }[] = [
  { label: "All", value: ALL_STATUS },
  { label: "On Sale", value: EVENT_STATUS.OnSale },
  { label: "Upcoming", value: EVENT_STATUS.Published },
  { label: "Sold Out", value: EVENT_STATUS.SoldOut },
  { label: "Past", value: EVENT_STATUS.Ended },
];

export const EVENT_SORT_OPTIONS: { label: string; value: EventSortOption }[] = [
  { label: "Featured", value: "featured" },
  { label: "Soonest", value: "date_asc" },
  { label: "Latest", value: "date_desc" },
];

export interface StatusUIConfig {
  badgeText: string;
  badgeVariant: "default" | "secondary" | "destructive" | "outline" | "success" | "warning";
  buttonLabel: string;
  buttonVariant: "default" | "secondary" | "destructive" | "outline" | "ghost" | "link";
  isNavigable: boolean;
  isConcluded?: boolean;
}

export const EVENT_STATUS_CONFIG: Record<EventStatus, StatusUIConfig> = {
  [EVENT_STATUS.OnSale]: {
    badgeText: "Flash Sale Live",
    badgeVariant: "success",
    buttonLabel: "Select Seats",
    buttonVariant: "default",
    isNavigable: true,
  },
  [EVENT_STATUS.Published]: {
    badgeText: "Coming Soon",
    badgeVariant: "secondary",
    buttonLabel: "View Schedule",
    buttonVariant: "secondary",
    isNavigable: true,
  },
  [EVENT_STATUS.SoldOut]: {
    badgeText: "Sold Out",
    badgeVariant: "destructive",
    buttonLabel: "View Venue",
    buttonVariant: "outline",
    isNavigable: true,
  },
  [EVENT_STATUS.Ended]: {
    badgeText: "Ended",
    badgeVariant: "outline",
    buttonLabel: "Concluded",
    buttonVariant: "ghost",
    isNavigable: false,
    isConcluded: true,
  },
  [EVENT_STATUS.Cancelled]: {
    badgeText: "Cancelled",
    badgeVariant: "destructive",
    buttonLabel: "Cancelled",
    buttonVariant: "outline",
    isNavigable: false,
    isConcluded: true,
  },
  [EVENT_STATUS.Draft]: {
    badgeText: "Draft",
    badgeVariant: "outline",
    buttonLabel: "Draft",
    buttonVariant: "outline",
    isNavigable: false,
    isConcluded: true,
  },
};
