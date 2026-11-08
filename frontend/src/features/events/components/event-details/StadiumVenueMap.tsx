"use client";

import { cn } from "@/shared/lib/utils";
import { Card } from "@/shared/ui/card";
import { SECTION_BLOCKS } from "../../config/stadiumLayout";
import { EVENT_STATUS, type EventDetails, type SectionOverview } from "../../types";
import {
  formatStartingPrice,
  getSectionAvailabilityLabel,
  getSectionTierColor,
  isSectionSoldOut,
} from "../../utils/eventFormatters";

interface StadiumVenueMapProps {
  event: EventDetails;
  priceFilter: number | null;
  hoveredSectionId: string | null;
  onHoverSection: (sectionId: string | null) => void;
  onSelectSection: (section: SectionOverview) => void;
}

function getBlockVisuals(
  isEligible: boolean,
  tierColor: string | null,
  isHovered: boolean
): { rectClass: string; rectStyle?: React.CSSProperties; textClass: string } {
  if (!isEligible) {
    return {
      rectClass: "fill-muted/30 stroke-border/40 stroke-[1px]",
      textClass: "fill-muted-foreground/50",
    };
  }

  if (tierColor && isHovered) {
    return {
      rectClass: "stroke-[1.75px]",
      rectStyle: { fill: tierColor, fillOpacity: 0.9, stroke: tierColor, strokeOpacity: 1 },
      textClass: "fill-white",
    };
  }

  if (tierColor) {
    return {
      rectClass: "stroke-[1.25px]",
      rectStyle: { fill: tierColor, fillOpacity: 0.3, stroke: tierColor, strokeOpacity: 0.85 },
      textClass: "fill-slate-900 dark:fill-white",
    };
  }

  if (isHovered) {
    return {
      rectClass: "fill-primary stroke-primary stroke-[1.75px]",
      textClass: "fill-primary-foreground",
    };
  }

  return {
    rectClass:
      "fill-slate-200 stroke-slate-400 stroke-[1.25px] hover:fill-primary/85 dark:fill-slate-700 dark:stroke-slate-500",
    textClass: "fill-slate-900 dark:fill-white",
  };
}

export function StadiumVenueMap({
  event,
  priceFilter,
  hoveredSectionId,
  onHoverSection,
  onSelectSection,
}: StadiumVenueMapProps) {
  const { sections, ticketTiers, currency, isOnSale, status } = event;
  const isUpcoming = status === EVENT_STATUS.Published;
  const hoveredSection = sections.find((s) => s.sectionId === hoveredSectionId) ?? null;
  const hasStadiumBlocks = sections.some((s) => Boolean(SECTION_BLOCKS[s.sectionName]));

  return (
    <Card className="relative overflow-hidden border-border/80 bg-card p-3 shadow-sm">
      <div className="mb-1.5 flex min-h-[34px] items-center justify-between gap-2 rounded-lg border border-border/60 bg-card px-3 py-1 text-xs">
        {hoveredSection ? (
          <>
            <span className="min-w-0 truncate font-extrabold text-foreground">
              {hoveredSection.sectionName}
            </span>
            <div className="flex shrink-0 items-center gap-3">
              <span className="text-muted-foreground">
                {getSectionAvailabilityLabel(
                  isUpcoming,
                  isSectionSoldOut(status, hoveredSection.availableSeats)
                )}
              </span>
              <span className="font-mono font-extrabold text-emerald-600 dark:text-emerald-400">
                {formatStartingPrice(hoveredSection.startingPrice, currency)}
              </span>
            </div>
          </>
        ) : (
          <span className="truncate text-muted-foreground">
            {isOnSale
              ? "Tap or click any block to select seats"
              : "Tap or click any block to inspect section layout"}
          </span>
        )}
      </div>

      {!hasStadiumBlocks ? (
        <div className="pt-2">
          <div className="rounded-md border border-primary/30 bg-primary/10 py-2 text-center text-xs font-bold uppercase tracking-widest text-primary">
            Stage / Performance Area
          </div>
          <div className="mt-3 grid gap-3 sm:grid-cols-2">
            {sections.map((section) => {
              const soldOut = isSectionSoldOut(status, section.availableSeats);
              const matchesPrice = priceFilter === null || section.startingPrice === priceFilter;
              const isEligible = !soldOut && matchesPrice;
              const isHovered = hoveredSectionId === section.sectionId;
              const tierColor = getSectionTierColor(section.startingPrice, ticketTiers);

              return (
                <button
                  key={section.sectionId}
                  type="button"
                  disabled={!isEligible}
                  onClick={() => onSelectSection(section)}
                  onMouseEnter={() => onHoverSection(section.sectionId)}
                  onMouseLeave={() => onHoverSection(null)}
                  style={
                    isEligible && tierColor
                      ? {
                          borderColor: tierColor,
                          backgroundColor: isHovered
                            ? `color-mix(in srgb, ${tierColor} 18%, transparent)`
                            : `color-mix(in srgb, ${tierColor} 8%, transparent)`,
                        }
                      : undefined
                  }
                  className={cn(
                    "flex flex-col gap-1.5 rounded-lg border p-3.5 text-left transition-all",
                    isEligible
                      ? "cursor-pointer border-border bg-card hover:border-primary"
                      : "cursor-not-allowed border-border/50 bg-muted/30 opacity-50"
                  )}
                >
                  <div className="flex items-center justify-between gap-2">
                    <span className="truncate text-sm font-bold text-foreground">
                      {section.sectionName}
                    </span>
                    <span className="font-mono text-xs font-extrabold text-emerald-600 dark:text-emerald-400">
                      {formatStartingPrice(section.startingPrice, currency)}
                    </span>
                  </div>
                  <span className="text-xs text-muted-foreground">
                    {getSectionAvailabilityLabel(isUpcoming, soldOut)}
                  </span>
                </button>
              );
            })}
          </div>
        </div>
      ) : (
        <div className="relative mx-auto w-full select-none">
          <svg
            viewBox="64 4 672 492"
            className="mx-auto h-auto max-h-[calc(100vh-13.5rem)] w-full"
            role="img"
            aria-label="Interactive 40-section stadium seating map"
          >
            <rect x="84" y="30" width="632" height="440" rx="20" fill="none" className="stroke-border stroke-[1.75px]" />

            <text x="400" y="18" textAnchor="middle" className="fill-muted-foreground text-[10px] font-bold uppercase tracking-widest">
              North Stand • VIP
            </text>
            <text x="400" y="488" textAnchor="middle" className="fill-muted-foreground text-[10px] font-bold uppercase tracking-widest">
              South Stand
            </text>

            <g className="pointer-events-none">
              <rect x="230" y="150" width="340" height="200" rx="4" fill="#15803d" className="stroke-border/80 stroke-2" />
              <g className="fill-none stroke-white/60 stroke-[1.5px]">
                <rect x="244" y="162" width="312" height="176" rx="3" />
                <line x1="400" y1="162" x2="400" y2="338" />
                <circle cx="400" cy="250" r="32" />
                <rect x="244" y="206" width="34" height="88" />
                <rect x="522" y="206" width="34" height="88" />
              </g>
            </g>

            {sections.map((section) => {
              const geo = SECTION_BLOCKS[section.sectionName];
              if (!geo) return null;

              const soldOut = isSectionSoldOut(status, section.availableSeats);
              const matchesPrice = priceFilter === null || section.startingPrice === priceFilter;
              const isEligible = !soldOut && matchesPrice;
              const isHovered = hoveredSectionId === section.sectionId;
              const tierColor = getSectionTierColor(section.startingPrice, ticketTiers);
              const visuals = getBlockVisuals(isEligible, tierColor, isHovered);

              return (
                <g
                  key={section.sectionId}
                  role={isEligible ? "button" : undefined}
                  tabIndex={isEligible ? 0 : undefined}
                  onClick={() => isEligible && onSelectSection(section)}
                  onKeyDown={(e) => {
                    if (isEligible && (e.key === "Enter" || e.key === " ")) {
                      e.preventDefault();
                      onSelectSection(section);
                    }
                  }}
                  onMouseEnter={() => onHoverSection(section.sectionId)}
                  onMouseLeave={() => onHoverSection(null)}
                  className={cn("focus:outline-none", isEligible ? "cursor-pointer" : "cursor-default")}
                  aria-label={isEligible ? `${section.sectionName}, ${formatStartingPrice(section.startingPrice, currency)}` : undefined}
                >
                  <rect
                    x={geo.x}
                    y={geo.y}
                    width={geo.size}
                    height={geo.size}
                    rx={3}
                    style={visuals.rectStyle}
                    className={cn("transition-all duration-150", visuals.rectClass)}
                  />
                  <text
                    x={geo.x + geo.size / 2}
                    y={geo.y + geo.size / 2 + 3.5}
                    textAnchor="middle"
                    className={cn("pointer-events-none text-[10px] font-bold transition-colors", visuals.textClass)}
                  >
                    {geo.label}
                  </text>
                </g>
              );
            })}
          </svg>
        </div>
      )}
    </Card>
  );
}
