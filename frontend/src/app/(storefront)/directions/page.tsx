import type { Metadata } from "next";
import Link from "next/link";
import {
  ArrowRight,
  Bus,
  Car,
  Clock,
  DoorOpen,
  ExternalLink,
  MapPin,
  Navigation,
  ShieldCheck,
  Train,
} from "lucide-react";
import { Badge } from "@/shared/ui/badge";
import { Button } from "@/shared/ui/button";
import { Card } from "@/shared/ui/card";
import { CopyButton } from "@/shared/ui/copy-button";
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/shared/ui/tabs";
import { StadiumGateDiagram } from "./StadiumGateDiagram";

export const metadata: Metadata = {
  title: "Directions & Getting Here | Chaotic Star Sea National Stadium",
  description:
    "Interactive map, transit routes, parking, and gate directory for Chaotic Star Sea National Stadium.",
};

const VENUE_NAME = "Chaotic Star Sea National Stadium";
const VENUE_ADDRESS =
  "1 Celestial Boulevard, Star Sea Arena Complex, Star Sea Metropolis";
const VENUE_COORDS = "20.842,105.832";
const GOOGLE_MAPS_DIR_URL = `https://www.google.com/maps/dir/?api=1&destination=${VENUE_COORDS}`;
const APPLE_MAPS_DIR_URL = `https://maps.apple.com/?daddr=${VENUE_COORDS}`;

function getMapEmbedUrl() {
  const apiKey = process.env.NEXT_PUBLIC_GOOGLE_MAPS_EMBED_KEY?.trim();
  if (apiKey) {
    return `https://www.google.com/maps/embed/v1/place?key=${encodeURIComponent(apiKey)}&q=${VENUE_COORDS}&zoom=16`;
  }
  return `https://maps.google.com/maps?q=${VENUE_COORDS}&z=16&output=embed`;
}

const TRANSIT_OPTIONS = [
  {
    title: "Metro Rail",
    badge: "Recommended",
    icon: Train,
    stop: "Central Arena Station (Line 1)",
    walkTime: "3-min walk to North Gate A",
    details: "Trains run every 4 minutes before and after events.",
  },
  {
    title: "Matchday Express Shuttle",
    icon: Bus,
    stop: "West Plaza Terminal (Routes 102 & 204)",
    walkTime: "2-min walk to West Gate C",
    details: "Departs every 10 minutes starting 3 hours before gates open.",
  },
] as const;

const DRIVING_OPTIONS = [
  {
    title: "On-Site Parking (P1 & P2)",
    icon: Car,
    details:
      "North Garage P1 (Gate A) & South Lot P2 (5-min walk to South Gate B). Advance booking recommended for major events.",
  },
  {
    title: "Taxi & Rideshare Drop-Off",
    icon: Navigation,
    details:
      "East Boulevard Bay (Zone C) — 3-min walk to East Gate D. Follow steward signs after events for staged pickup.",
  },
] as const;

export default function DirectionsPage() {
  return (
    <div className="mx-auto max-w-7xl space-y-8 px-4 py-8 sm:px-6 lg:px-8">
      <section className="grid grid-cols-1 gap-6 lg:grid-cols-12 lg:items-stretch">
        <Card className="flex flex-col justify-between gap-6 border-border/80 bg-card p-6 shadow-xs lg:col-span-5">
          <div className="space-y-4">
            <div className="inline-flex items-center gap-1.5 text-xs font-semibold uppercase tracking-wider text-primary">
              <MapPin className="h-3.5 w-3.5" />
              <span>Getting Here</span>
            </div>

            <h1 className="text-2xl font-extrabold tracking-tight text-foreground sm:text-3xl">
              {VENUE_NAME}
            </h1>

            <div className="flex items-start justify-between gap-3 rounded-lg border border-border/70 bg-muted/40 p-3.5">
              <p className="text-sm font-medium leading-relaxed text-foreground">
                {VENUE_ADDRESS}
              </p>
              <CopyButton
                value={VENUE_ADDRESS}
                label="Copy stadium address"
                successMessage="Address copied"
              />
            </div>

            <div className="flex items-start gap-2 text-xs leading-relaxed text-muted-foreground">
              <Clock className="mt-0.5 h-4 w-4 shrink-0 text-primary" />
              <span>
                Gates open 2 hours before start. Plan to arrive 45 minutes early
                on peak event days.
              </span>
            </div>
          </div>

          <div className="grid grid-cols-1 gap-2.5 sm:grid-cols-2">
            <Button
              asChild
              className="gap-2 bg-amber-400 font-bold text-slate-950 hover:bg-amber-300"
            >
              <a
                href={GOOGLE_MAPS_DIR_URL}
                target="_blank"
                rel="noopener noreferrer"
              >
                <Navigation className="h-4 w-4" />
                Google Maps
              </a>
            </Button>
            <Button asChild variant="outline" className="gap-2">
              <a
                href={APPLE_MAPS_DIR_URL}
                target="_blank"
                rel="noopener noreferrer"
              >
                <ExternalLink className="h-4 w-4" />
                Apple Maps
              </a>
            </Button>
          </div>
        </Card>

        <Card className="aspect-[16/10] min-h-[300px] overflow-hidden border-border/80 bg-muted shadow-xs lg:col-span-7 lg:aspect-auto lg:h-full lg:min-h-[360px]">
          <iframe
            title={`Map showing location of ${VENUE_NAME}`}
            src={getMapEmbedUrl()}
            className="h-full w-full border-0"
            loading="lazy"
            allowFullScreen
            referrerPolicy="no-referrer-when-downgrade"
          />
        </Card>
      </section>

      <Tabs defaultValue="transit" className="w-full">
        <TabsList className="grid h-auto w-full grid-cols-3 sm:inline-flex sm:w-auto">
          <TabsTrigger value="transit">
            <Train className="mr-1.5 hidden h-3.5 w-3.5 sm:inline" />
            Public Transit
          </TabsTrigger>
          <TabsTrigger value="driving">
            <Car className="mr-1.5 hidden h-3.5 w-3.5 sm:inline" />
            Driving
          </TabsTrigger>
          <TabsTrigger value="gates">
            <DoorOpen className="mr-1.5 hidden h-3.5 w-3.5 sm:inline" />
            Gates &amp; Entry
          </TabsTrigger>
        </TabsList>

        <TabsContent value="transit" className="mt-4">
          <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
            {TRANSIT_OPTIONS.map((option) => {
              const Icon = option.icon;
              return (
                <Card
                  key={option.title}
                  className="space-y-3 border-border/80 bg-card p-5 shadow-xs"
                >
                  <div className="flex items-center justify-between gap-2">
                    <div className="flex items-center gap-2.5">
                      <div className="flex h-8 w-8 shrink-0 items-center justify-center rounded-lg bg-primary/10 text-primary">
                        <Icon className="h-4 w-4" />
                      </div>
                      <h2 className="text-sm font-bold text-foreground">
                        {option.title}
                      </h2>
                    </div>
                    {"badge" in option && (
                      <Badge variant="secondary">{option.badge}</Badge>
                    )}
                  </div>
                  <div className="space-y-1 text-xs">
                    <p className="font-semibold text-foreground">
                      {option.stop}
                    </p>
                    <p className="font-medium text-primary">{option.walkTime}</p>
                    <p className="text-muted-foreground">{option.details}</p>
                  </div>
                </Card>
              );
            })}
          </div>
        </TabsContent>

        <TabsContent value="driving" className="mt-4 space-y-3">
          <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
            {DRIVING_OPTIONS.map((option) => {
              const Icon = option.icon;
              return (
                <Card
                  key={option.title}
                  className="space-y-2.5 border-border/80 bg-card p-5 shadow-xs"
                >
                  <div className="flex items-center gap-2.5">
                    <div className="flex h-8 w-8 shrink-0 items-center justify-center rounded-lg bg-primary/10 text-primary">
                      <Icon className="h-4 w-4" />
                    </div>
                    <h2 className="text-sm font-bold text-foreground">
                      {option.title}
                    </h2>
                  </div>
                  <p className="text-xs leading-relaxed text-muted-foreground">
                    {option.details}
                  </p>
                </Card>
              );
            })}
          </div>
          <p className="text-xs text-muted-foreground">
            Road traffic builds 90 minutes before start time; public transit is
            the fastest option.
          </p>
        </TabsContent>

        <TabsContent value="gates" className="mt-4 space-y-4">
          <StadiumGateDiagram />

          <div className="flex flex-col gap-3 rounded-xl border border-border/70 bg-muted/30 p-4 sm:flex-row sm:items-center sm:justify-between">
            <div className="flex items-start gap-2.5 text-xs text-muted-foreground">
              <ShieldCheck className="mt-0.5 h-4 w-4 shrink-0 text-emerald-600 dark:text-emerald-400" />
              <span>
                Small bags up to A4 size (21 × 30 cm) permitted. Step-free
                accessible entrances and lifts are available at Gates A &amp; C.
              </span>
            </div>
            <Button
              asChild
              size="sm"
              variant="outline"
              className="shrink-0 gap-1.5"
            >
              <Link href="/">
                <span>Browse Events</span>
                <ArrowRight className="h-3.5 w-3.5" />
              </Link>
            </Button>
          </div>
        </TabsContent>
      </Tabs>
    </div>
  );
}
