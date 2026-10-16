import { Suspense } from "react";
import type { Metadata } from "next";
import {
  EventsCatalogSkeleton,
  EventsCatalogView,
  HomeFaqSection,
  HomeHero,
  HomeHowItWorks,
  HomeTrustSidebar,
} from "@/features/events";

export const metadata: Metadata = {
  title: "Chaotic Star Sea Stadium — Official Box Office & Tickets",
  description:
    "Browse upcoming concerts, sports matches, and festivals at Chaotic Star Sea National Stadium and select your seats directly on the interactive map.",
};

export default function StorefrontHomePage() {
  return (
    <div className="flex flex-col">
      <HomeHero />

      <Suspense
        fallback={
          <div className="mx-auto max-w-7xl px-4 py-8 sm:px-6 lg:px-8">
            <EventsCatalogSkeleton />
          </div>
        }
      >
        <EventsCatalogView sidebar={<HomeTrustSidebar />} />
      </Suspense>

      <HomeHowItWorks />
      <HomeFaqSection />
    </div>
  );
}
