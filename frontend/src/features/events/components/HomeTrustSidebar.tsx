import Link from "next/link";
import { ArrowRight, Check, Clock, Smartphone } from "lucide-react";
import { Card } from "@/shared/ui/card";

export function HomeTrustSidebar() {
  return (
    <aside className="lg:sticky lg:top-4">
      <Card className="border-border/80 bg-card p-5 shadow-xs space-y-4">
        <div className="space-y-1">
          <h3 className="text-sm font-extrabold text-foreground">
            Booking Info
          </h3>
          <p className="text-xs leading-relaxed text-muted-foreground">
            1 Celestial Boulevard • Gates open 2 hours before start time.
          </p>
        </div>

        <ul className="space-y-2.5 border-y border-border/60 py-3.5 text-xs text-muted-foreground">
          <li className="flex items-start gap-2">
            <Check className="mt-0.5 h-3.5 w-3.5 shrink-0 text-emerald-600 dark:text-emerald-400" />
            <span>All prices shown in USD with no hidden checkout fees</span>
          </li>
          <li className="flex items-start gap-2">
            <Smartphone className="mt-0.5 h-3.5 w-3.5 shrink-0 text-emerald-600 dark:text-emerald-400" />
            <span>Instant digital QR tickets for mobile gate entry</span>
          </li>
          <li className="flex items-start gap-2">
            <Clock className="mt-0.5 h-3.5 w-3.5 shrink-0 text-emerald-600 dark:text-emerald-400" />
            <span>5-minute seat hold while you complete checkout</span>
          </li>
        </ul>

        <div className="flex flex-col gap-2">
          <Link
            href="/directions"
            className="inline-flex items-center justify-between text-xs font-semibold text-primary transition-colors hover:text-primary/80"
          >
            <span>Directions &amp; Venue Map</span>
            <ArrowRight className="h-3.5 w-3.5" />
          </Link>
          <a
            href="#faq"
            className="inline-flex items-center justify-between text-xs font-semibold text-primary transition-colors hover:text-primary/80"
          >
            <span>Read FAQ</span>
            <ArrowRight className="h-3.5 w-3.5" />
          </a>
        </div>
      </Card>
    </aside>
  );
}
