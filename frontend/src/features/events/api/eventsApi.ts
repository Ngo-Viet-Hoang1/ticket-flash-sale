import { api } from "@/shared/api";
import type {
  EventDetails,
  EventsQueryParams,
  EventsSlice,
  SectionSeatMap,
} from "../types";

export const eventsApi = {
  getEvents: (params?: EventsQueryParams) =>
    api.get<EventsSlice>("/v1/events", { params }),

  getEventDetails: (id: string) => api.get<EventDetails>(`/v1/events/${id}`),

  getSectionSeats: (eventId: string, sectionId: string) =>
    api.get<SectionSeatMap>(
      `/v1/events/${eventId}/sections/${sectionId}/seats`,
    ),
};
