import { Suspense } from "react";
import type { Metadata } from "next";
import { connection } from "next/server";
import { eventsApi } from "@/features/events/api/eventsApi";
import { EventDetailsView } from "@/features/events/components/event-details/EventDetailsView";
import { EventDetailsSkeleton } from "@/features/events/components/event-details/EventDetailsSkeleton";

interface PageProps {
  params: Promise<{ id: string }>;
}

const GUID_REGEX = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

export async function generateMetadata({ params }: PageProps): Promise<Metadata> {
  await connection();
  const { id } = await params;

  if (!GUID_REGEX.test(id)) {
    return {
      title: "Event Not Found | Chaotic Star Sea National Stadium",
      description: "The requested event could not be found.",
    };
  }

  try {
    const event = await eventsApi.getEventDetails(id);
    return {
      title: `${event.title} | Chaotic Star Sea National Stadium`,
      description:
        event.description ||
        `Book tickets for ${event.title} at ${event.venue.name}, ${event.venue.city}. Official Flash Sale box office.`,
      openGraph: {
        title: event.title,
        description: event.description || undefined,
        images: event.bannerUrl ? [{ url: event.bannerUrl }] : [],
      },
    };
  } catch {
    return {
      title: "Event Details | Chaotic Star Sea National Stadium",
      description: "Explore seating plan and live ticket availability at Chaotic Star Sea National Stadium.",
    };
  }
}

async function EventDetailsContent({ params }: PageProps) {
  const { id } = await params;
  return <EventDetailsView eventId={id} />;
}

export default function EventDetailPage({ params }: PageProps) {
  return (
    <Suspense fallback={<EventDetailsSkeleton />}>
      <EventDetailsContent params={params} />
    </Suspense>
  );
}
