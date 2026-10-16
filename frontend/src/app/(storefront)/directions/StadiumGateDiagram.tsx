"use client";

import { useState } from "react";
import {
  Bus,
  Car,
  ChevronDown,
  ChevronLeft,
  ChevronRight,
  ChevronUp,
  Clock,
  DoorOpen,
  Navigation,
  Train,
  type LucideIcon,
} from "lucide-react";
import { cn } from "@/shared/lib/utils";
import { Badge } from "@/shared/ui/badge";
import { Card } from "@/shared/ui/card";

type GateId = "A" | "B" | "C" | "D";

interface GateInfo {
  direction: string;
  compass: string;
  summary: string;
  turnstiles: string;
  accessible: boolean;
  access: { icon: LucideIcon; label: string; walk: string }[];
  facilities: string;
}

const GATES: Record<GateId, GateInfo> = {
  A: {
    direction: "North Entrance",
    compass: "North",
    summary: "Stand A & VIP · Corners A-C & A-D",
    turnstiles: "Turnstiles 1–12",
    accessible: true,
    access: [
      { icon: Train, label: "Metro Line 1 · Central Arena", walk: "3 min walk" },
      { icon: Car, label: "North Garage P1", walk: "1 min walk" },
    ],
    facilities: "VIP hospitality lane, step-free elevator, and bag drop desk.",
  },
  B: {
    direction: "South Entrance",
    compass: "South",
    summary: "Stand B · Corners B-C & B-D",
    turnstiles: "Turnstiles 13–24",
    accessible: false,
    access: [{ icon: Car, label: "South Lot P2", walk: "5 min walk" }],
    facilities: "Direct concourse ramp from South Lot P2 and family entry lane.",
  },
  C: {
    direction: "West Entrance",
    compass: "West",
    summary: "Stand C · Corners A-C & B-C",
    turnstiles: "Turnstiles 25–36",
    accessible: true,
    access: [{ icon: Bus, label: "West Plaza Shuttle (102 & 204)", walk: "2 min walk" }],
    facilities: "Step-free accessible turnstiles, elevator, and West Plaza box office.",
  },
  D: {
    direction: "East Entrance",
    compass: "East",
    summary: "Stand D · Corners A-D & B-D",
    turnstiles: "Turnstiles 37–48",
    accessible: false,
    access: [{ icon: Navigation, label: "East Boulevard Rideshare Bay", walk: "3 min walk" }],
    facilities: "Staged post-event taxi pickup queue and east concourse food court.",
  },
};

function GateButton({
  id,
  selected,
  vertical = false,
  onSelect,
}: {
  id: GateId;
  selected: boolean;
  vertical?: boolean;
  onSelect: (id: GateId) => void;
}) {
  return (
    <button
      type="button"
      aria-pressed={selected}
      onClick={() => onSelect(id)}
      className={cn(
        "rounded-full border font-extrabold transition-colors focus-visible:outline-hidden focus-visible:ring-2 focus-visible:ring-primary",
        vertical ? "flex w-11 flex-col items-center py-2 text-[10px] leading-tight sm:w-12" : "px-3.5 py-1 text-[11px]",
        selected
          ? "border-amber-500 bg-amber-400 text-slate-950 shadow-xs"
          : "border-border bg-card text-foreground hover:border-primary/50",
      )}
    >
      <span>Gate {id}</span>
      <span className={cn("font-semibold opacity-75", vertical ? "mt-0.5 text-[9px]" : "ml-1")}>
        {vertical ? GATES[id].compass : `· ${GATES[id].compass}`}
      </span>
    </button>
  );
}

function ZoneCell({
  label,
  gates,
  selectedGate,
  side,
  onSelect,
}: {
  label: string;
  gates: GateId[];
  selectedGate: GateId;
  side?: "left" | "right";
  onSelect: (gates: GateId[]) => void;
}) {
  const isActive = gates.includes(selectedGate);
  return (
    <button
      type="button"
      aria-label={`${label}, enter via Gate ${gates.join(" or ")}`}
      onClick={() => onSelect(gates)}
      className={cn(
        "flex items-center justify-center rounded-md border px-1 text-center text-[10px] font-bold tracking-wide transition-colors focus-visible:outline-hidden focus-visible:ring-2 focus-visible:ring-primary",
        side ? "h-full w-full" : "h-8",
        isActive
          ? "border-amber-500/80 bg-amber-400/20 text-amber-800 dark:text-amber-300"
          : "border-border/60 bg-muted/60 text-muted-foreground hover:bg-muted hover:text-foreground",
      )}
    >
      <span className={cn(side && "[writing-mode:vertical-rl]", side === "left" && "rotate-180")}>
        {label}
      </span>
    </button>
  );
}

export function StadiumGateDiagram() {
  const [selectedGate, setSelectedGate] = useState<GateId>("A");
  const active = GATES[selectedGate];

  const selectZone = (gates: GateId[]) => {
    setSelectedGate((prev) => (gates.length > 1 && gates[0] === prev ? gates[1] : gates[0]));
  };

  return (
    <div className="grid grid-cols-1 gap-4 lg:grid-cols-12 lg:items-stretch">
      <Card className="flex flex-col justify-between gap-3 border-border/80 bg-card p-4 shadow-xs lg:col-span-6">
        <div className="flex items-center justify-between gap-2">
          <span className="text-xs font-semibold text-foreground">Stadium Gate Map</span>
          <span className="text-[11px] text-muted-foreground">Tap a gate or section</span>
        </div>

        <div className="mx-auto flex w-full max-w-[380px] flex-col items-center gap-1.5 select-none">
          <GateButton id="A" selected={selectedGate === "A"} onSelect={setSelectedGate} />
          <ChevronDown
            aria-hidden="true"
            className={cn("h-4 w-4 transition-colors", selectedGate === "A" ? "text-amber-500" : "text-border")}
          />

          <div className="flex w-full items-center gap-1.5">
            <GateButton id="C" selected={selectedGate === "C"} vertical onSelect={setSelectedGate} />
            <ChevronRight
              aria-hidden="true"
              className={cn("h-4 w-4 shrink-0 transition-colors", selectedGate === "C" ? "text-amber-500" : "text-border")}
            />

            <div className="flex-1 rounded-2xl border border-border bg-muted/30 p-1.5 sm:p-2">
              <div className="grid grid-cols-[38px_1fr_38px] gap-1.5 sm:grid-cols-[46px_1fr_46px]">
                <ZoneCell label="A-C" gates={["A", "C"]} selectedGate={selectedGate} onSelect={selectZone} />
                <ZoneCell label="Stand A · VIP" gates={["A"]} selectedGate={selectedGate} onSelect={selectZone} />
                <ZoneCell label="A-D" gates={["A", "D"]} selectedGate={selectedGate} onSelect={selectZone} />

                <ZoneCell label="Stand C" gates={["C"]} selectedGate={selectedGate} side="left" onSelect={selectZone} />
                <div
                  aria-hidden="true"
                  className="relative flex h-20 items-center justify-center rounded-md border border-emerald-600/40 bg-emerald-500/15 sm:h-24 dark:border-emerald-400/35 dark:bg-emerald-500/20"
                >
                  <span className="absolute inset-y-0 left-1/2 w-px bg-emerald-600/35 dark:bg-emerald-400/35" />
                  <span className="h-7 w-7 rounded-full border border-emerald-600/35 dark:border-emerald-400/35" />
                </div>
                <ZoneCell label="Stand D" gates={["D"]} selectedGate={selectedGate} side="right" onSelect={selectZone} />

                <ZoneCell label="B-C" gates={["B", "C"]} selectedGate={selectedGate} onSelect={selectZone} />
                <ZoneCell label="Stand B" gates={["B"]} selectedGate={selectedGate} onSelect={selectZone} />
                <ZoneCell label="B-D" gates={["B", "D"]} selectedGate={selectedGate} onSelect={selectZone} />
              </div>
            </div>

            <ChevronLeft
              aria-hidden="true"
              className={cn("h-4 w-4 shrink-0 transition-colors", selectedGate === "D" ? "text-amber-500" : "text-border")}
            />
            <GateButton id="D" selected={selectedGate === "D"} vertical onSelect={setSelectedGate} />
          </div>

          <ChevronUp
            aria-hidden="true"
            className={cn("h-4 w-4 transition-colors", selectedGate === "B" ? "text-amber-500" : "text-border")}
          />
          <GateButton id="B" selected={selectedGate === "B"} onSelect={setSelectedGate} />
        </div>
      </Card>

      <Card className="flex flex-col justify-between gap-4 border-border/80 bg-card p-5 shadow-xs lg:col-span-6">
        <div className="space-y-4">
          <div className="space-y-1.5">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <div className="flex items-center gap-2.5">
                <span className="rounded-md bg-amber-400 px-2.5 py-0.5 font-mono text-xs font-extrabold text-slate-950">
                  Gate {selectedGate}
                </span>
                <h3 className="text-sm font-bold text-foreground">{active.direction}</h3>
              </div>
              {active.accessible && (
                <Badge
                  variant="secondary"
                  className="bg-emerald-500/10 text-[11px] text-emerald-700 dark:text-emerald-400"
                >
                  Step-free
                </Badge>
              )}
            </div>
            <p className="text-xs text-muted-foreground">{active.summary}</p>
          </div>

          <div className="flex flex-wrap items-center gap-x-4 gap-y-1.5 rounded-lg border border-border/60 bg-muted/30 px-3 py-2 text-xs text-foreground">
            <span className="inline-flex items-center gap-1.5 font-medium">
              <DoorOpen className="h-3.5 w-3.5 text-primary" />
              <span>{active.turnstiles}</span>
            </span>
            <span className="inline-flex items-center gap-1.5 text-muted-foreground">
              <Clock className="h-3.5 w-3.5 text-primary" />
              <span>Opens 2h before start</span>
            </span>
          </div>

          <div className="space-y-2 border-t border-border/60 pt-3">
            <p className="text-[11px] font-semibold uppercase tracking-wider text-muted-foreground">
              Closest Access
            </p>
            <div className="space-y-2">
              {active.access.map(({ icon: Icon, label, walk }) => (
                <div key={label} className="flex items-center justify-between gap-2 text-xs">
                  <span className="flex items-center gap-2 text-foreground">
                    <Icon className="h-3.5 w-3.5 shrink-0 text-muted-foreground" />
                    <span>{label}</span>
                  </span>
                  <span className="shrink-0 font-medium text-primary">{walk}</span>
                </div>
              ))}
            </div>
          </div>
        </div>

        <p className="border-t border-border/60 pt-3 text-xs text-muted-foreground">
          {active.facilities}
        </p>
      </Card>
    </div>
  );
}
