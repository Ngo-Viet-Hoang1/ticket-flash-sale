import {
  useQuery,
  useInfiniteQuery,
  keepPreviousData,
} from "@tanstack/react-query";
import { eventsApi } from "./eventsApi";
import type { EventsQueryParams } from "../types";

export const eventKeys = {
  all: ["events"] as const,
  lists: () => [...eventKeys.all, "list"] as const,
  infinite: (params?: Omit<EventsQueryParams, "pageNumber">) =>
    [...eventKeys.lists(), "infinite", params] as const,
  details: () => [...eventKeys.all, "detail"] as const,
  detail: (id: string) => [...eventKeys.details(), id] as const,
  sectionSeats: (eventId: string, sectionId: string) =>
    [...eventKeys.detail(eventId), "sections", sectionId, "seats"] as const,
};

export const useInfiniteEventsQuery = (
  params?: Omit<EventsQueryParams, "pageNumber">,
) => {
  return useInfiniteQuery({
    queryKey: eventKeys.infinite(params),
    queryFn: ({ pageParam = 1 }) =>
      eventsApi.getEvents({ ...params, pageNumber: pageParam, pageSize: 6 }),
    initialPageParam: 1,
    getNextPageParam: (lastPage) =>
      lastPage.hasNextPage ? lastPage.pageNumber + 1 : undefined,
    placeholderData: keepPreviousData,
    staleTime: 30_000,
  });
};

export const useEventDetailsQuery = (id: string) => {
  return useQuery({
    queryKey: eventKeys.detail(id),
    queryFn: () => eventsApi.getEventDetails(id),
    enabled: Boolean(id),
    staleTime: 30_000,
  });
};

export const useSectionSeatsQuery = (eventId: string, sectionId: string) => {
  return useQuery({
    queryKey: eventKeys.sectionSeats(eventId, sectionId),
    queryFn: () => eventsApi.getSectionSeats(eventId, sectionId),
    enabled: Boolean(eventId && sectionId),
    staleTime: 5_000,
  });
};
