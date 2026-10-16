import Image from "next/image";
import { ArrowDown } from "lucide-react";
import { Button } from "@/shared/ui/button";

const STADIUM_HERO_IMAGE = "/images/hero-stadium.jpg";

export function HomeHero() {
  return (
    <section className="relative -mt-14 flex min-h-[380px] items-center overflow-hidden bg-blue-950 pt-14 text-white sm:min-h-[440px]">
      <Image
        src={STADIUM_HERO_IMAGE}
        alt="Chaotic Star Sea National Stadium under night floodlights"
        fill
        priority
        sizes="100vw"
        className="object-cover object-center opacity-55"
      />
      <div className="pointer-events-none absolute inset-0 bg-gradient-to-b from-blue-950/70 via-blue-900/50 to-blue-950/85" />

      <div className="relative mx-auto max-w-7xl px-4 py-16 sm:px-6 sm:py-24 lg:px-8">
        <div className="mx-auto max-w-3xl space-y-5 text-center">
          <p className="inline-flex items-center rounded-full border border-white/25 bg-white/10 px-3.5 py-1 text-xs font-bold uppercase tracking-widest text-white/95 backdrop-blur-xs">
            Chaotic Star Sea Stadium • Official Box Office
          </p>

          <h1 className="text-3xl font-black tracking-tight text-white drop-shadow-md sm:text-5xl">
            Live Events &amp; Official Tickets
          </h1>

          <p className="mx-auto max-w-2xl text-sm font-medium leading-relaxed text-white/90 sm:text-base">
            Browse upcoming concerts, matches, and festivals. Choose your seats
            directly on the interactive stadium map and check out in minutes.
          </p>

          <div className="flex justify-center pt-2">
            <Button
              asChild
              size="lg"
              className="gap-2 bg-amber-400 hover:bg-amber-300 text-slate-950 font-bold shadow-lg"
            >
              <a href="#events-catalog">
                <span>Explore Events</span>
                <ArrowDown className="h-4 w-4" />
              </a>
            </Button>
          </div>
        </div>
      </div>
    </section>
  );
}
