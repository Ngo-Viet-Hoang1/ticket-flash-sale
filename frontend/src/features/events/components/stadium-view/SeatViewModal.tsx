"use client";

import { useCallback, useMemo, useRef, useState } from "react";
import dynamic from "next/dynamic";
import * as DialogPrimitive from "@radix-ui/react-dialog";
import { Rotate3D, X } from "lucide-react";
import { cn } from "@/shared/lib/utils";
import { Dialog, DialogClose, DialogDescription, DialogOverlay, DialogPortal, DialogTitle } from "@/shared/ui/dialog";
import { getSectionPlacement, SECTION_BLOCKS } from "../../config/stadiumLayout";
import type { SeatCameraPose } from "./stadiumCamera";
import { buildMiniMapConePath, StadiumMiniMap2D } from "./StadiumMiniMap2D";

const DynamicStadiumCanvas3D = dynamic(() => import("./StadiumCanvas3D").then((m) => m.StadiumCanvas3D), {
  ssr: false,
  loading: () => (
    <div className="flex h-full w-full items-center justify-center bg-slate-900 text-xs text-slate-300">
      Loading 3D stadium view…
    </div>
  ),
});

const normalizeAngle = (rad: number) => Math.atan2(Math.sin(rad), Math.cos(rad));

export interface SeatViewModalProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  sectionName: string;
  eventTitle: string;
  venueName?: string;
  pose: SeatCameraPose;
}

export function SeatViewModal({
  open,
  onOpenChange,
  sectionName,
  eventTitle,
  venueName,
  pose,
}: SeatViewModalProps) {
  const [hasInteracted, setHasInteracted] = useState(false);
  const conePathRef = useRef<SVGPathElement | null>(null);
  const hasInteractedRef = useRef(false);

  const initialConePath = useMemo(
    () => buildMiniMapConePath(sectionName, pose.defaultYaw, pose.defaultFov),
    [sectionName, pose.defaultYaw, pose.defaultFov]
  );

  const handleOpenChange = (nextOpen: boolean) => {
    setHasInteracted(false);
    hasInteractedRef.current = false;
    onOpenChange(nextOpen);
  };

  const handleCameraChange = useCallback(
    (yaw: number, pitch: number, fov: number) => {
      conePathRef.current?.setAttribute("d", buildMiniMapConePath(sectionName, yaw, fov));
      if (hasInteractedRef.current) return;

      const angularDiff = Math.hypot(normalizeAngle(yaw - pose.defaultYaw), pitch - pose.defaultPitch);
      if (angularDiff <= 0.04 && Math.abs(fov - pose.defaultFov) <= 1.5) return;

      hasInteractedRef.current = true;
      setHasInteracted(true);
    },
    [sectionName, pose.defaultYaw, pose.defaultPitch, pose.defaultFov]
  );

  const blockCode = SECTION_BLOCKS[sectionName]?.label;
  const zoneLabel = getSectionPlacement(sectionName).label.split("•")[0]?.trim() || "Stadium Map";
  const radarHeaderLabel = blockCode ? `${blockCode} · ${zoneLabel}` : zoneLabel;

  return (
    <Dialog open={open} onOpenChange={handleOpenChange}>
      <DialogPortal>
        <DialogOverlay />
        <DialogPrimitive.Content className="fixed inset-0 z-50 h-dvh w-screen overflow-hidden bg-slate-900 text-slate-50 focus:outline-none data-[state=open]:animate-in data-[state=closed]:animate-out data-[state=closed]:fade-out-0 data-[state=open]:fade-in-0">
          <div className="relative h-full w-full">
            {open ? (
              <DynamicStadiumCanvas3D
                pose={pose}
                eventTitle={eventTitle}
                onCameraChange={handleCameraChange}
                className="h-full w-full"
              />
            ) : null}

            <div className="pointer-events-none fixed inset-x-0 top-0 z-10 flex items-start justify-between gap-4 bg-gradient-to-b from-slate-950/70 via-slate-950/30 to-transparent px-4 pt-3.5 pb-10 sm:px-6">
              <div className="min-w-0">
                <DialogTitle className="truncate text-sm font-bold text-white drop-shadow-xs sm:text-base">
                  {sectionName} · 360° View
                </DialogTitle>
                <DialogDescription className="truncate text-xs text-slate-200/90 drop-shadow-xs">
                  {eventTitle}
                  {venueName ? ` • ${venueName}` : ""}
                </DialogDescription>
              </div>

              <DialogClose
                aria-label="Close 360 seat view"
                className="pointer-events-auto inline-flex h-9 w-9 shrink-0 items-center justify-center rounded-full border border-white/25 bg-slate-900/60 text-white shadow-md backdrop-blur-md transition-colors hover:bg-slate-800/85 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-white/60"
              >
                <X className="h-4 w-4" />
              </DialogClose>
            </div>

            <div
              aria-hidden={hasInteracted}
              className={cn(
                "pointer-events-none absolute bottom-4 left-4 z-10 inline-flex items-center gap-1.5 rounded-full border border-white/15 bg-slate-900/65 px-3 py-1.5 text-xs font-medium text-slate-100 shadow-lg backdrop-blur-md transition-opacity duration-500 sm:bottom-5 sm:left-5",
                hasInteracted ? "opacity-0" : "opacity-100"
              )}
            >
              <Rotate3D className="h-3.5 w-3.5 shrink-0 text-slate-200" />
              <span>Drag to look • Scroll to zoom • Double-click to recenter</span>
            </div>

            <div className="pointer-events-none absolute right-4 bottom-4 z-10 flex w-48 flex-col overflow-hidden rounded-xl border border-white/20 bg-slate-900/70 shadow-xl backdrop-blur-md sm:right-5 sm:bottom-5 sm:w-56">
              <div className="truncate border-b border-white/15 px-2.5 py-1.5 text-[10px] font-semibold tracking-wide text-slate-100 uppercase">
                {radarHeaderLabel}
              </div>
              <div className="p-1.5">
                <StadiumMiniMap2D
                  activeSectionName={sectionName}
                  conePathRef={conePathRef}
                  initialConePath={initialConePath}
                  className="border-0 bg-transparent p-0"
                />
              </div>
            </div>
          </div>
        </DialogPrimitive.Content>
      </DialogPortal>
    </Dialog>
  );
}
