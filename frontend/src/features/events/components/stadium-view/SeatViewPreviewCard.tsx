"use client";

import { useEffect, useMemo, useState } from "react";
import { Loader2, Maximize2 } from "lucide-react";
import { cn } from "@/shared/lib/utils";
import { computeSeatCameraPose } from "./stadiumCamera";
import { SeatViewModal } from "./SeatViewModal";

const MAX_PREVIEW_CACHE = 40;
const previewCache = new Map<string, string>();

function setCachedPreview(key: string, url: string): void {
  if (previewCache.has(key)) previewCache.delete(key);
  else if (previewCache.size >= MAX_PREVIEW_CACHE) {
    const oldestKey = previewCache.keys().next().value;
    if (oldestKey !== undefined) previewCache.delete(oldestKey);
  }
  previewCache.set(key, url);
}

function renderPreviewBody(captureFailed: boolean, displayUrl: string | null, sectionName: string) {
  if (captureFailed) {
    return (
      <div className="flex h-full w-full items-center justify-center px-3 text-center text-xs font-medium text-slate-300">
        360° preview unavailable
      </div>
    );
  }

  if (displayUrl) {
    return (
      // eslint-disable-next-line @next/next/no-img-element
      <img
        src={displayUrl}
        alt={`360° section view from ${sectionName}`}
        className="h-full w-full object-cover"
      />
    );
  }

  return (
    <div className="relative flex h-full w-full items-center justify-center bg-gradient-to-b from-sky-950/70 via-slate-900 to-slate-950">
      <div className="absolute inset-0 animate-pulse bg-gradient-to-r from-transparent via-white/5 to-transparent" />
      <span className="relative inline-flex items-center gap-1.5 rounded-full bg-black/60 px-3 py-1 text-[11px] font-medium text-slate-100 ring-1 ring-white/15 backdrop-blur-xs">
        <Loader2 className="h-4 w-4 animate-spin text-sky-300" />
        Rendering 3D view...
      </span>
    </div>
  );
}

export interface SeatViewPreviewCardProps {
  sectionName: string;
  eventTitle: string;
  venueName?: string;
  className?: string;
}

export function SeatViewPreviewCard({
  sectionName,
  eventTitle,
  venueName,
  className,
}: SeatViewPreviewCardProps) {
  const [open, setOpen] = useState(false);
  const [result, setResult] = useState<{ key: string; url: string | null; failed: boolean } | null>(null);

  const pose = useMemo(() => computeSeatCameraPose(sectionName), [sectionName]);
  const cacheKey = `${eventTitle}|${sectionName}`;
  const cachedUrl = previewCache.get(cacheKey);
  const displayUrl = cachedUrl ?? (result?.key === cacheKey ? result.url : null);
  const captureFailed = !cachedUrl && result?.key === cacheKey && result.failed;

  useEffect(() => {
    if (open) return;

    const hit = previewCache.get(cacheKey);
    if (hit !== undefined) {
      previewCache.delete(cacheKey);
      previewCache.set(cacheKey, hit);
      return;
    }

    let cancelled = false;
    let rafId = 0;
    let timerId = 0;

    const runCapture = async () => {
      if (cancelled) return;
      try {
        const { captureSeatPreview, isStadiumCanvasBusy } = await import("./stadiumEngine");
        if (cancelled || isStadiumCanvasBusy()) return;

        const dataUrl = captureSeatPreview(pose, eventTitle);
        if (cancelled) return;

        if (dataUrl) {
          setCachedPreview(cacheKey, dataUrl);
          setResult({ key: cacheKey, url: dataUrl, failed: false });
        } else {
          setResult({ key: cacheKey, url: null, failed: true });
        }
      } catch {
        if (!cancelled) setResult({ key: cacheKey, url: null, failed: true });
      }
    };

    rafId = window.requestAnimationFrame(() => {
      if (cancelled) return;
      timerId = window.setTimeout(() => void runCapture(), 0);
    });

    return () => {
      cancelled = true;
      if (rafId !== 0) window.cancelAnimationFrame(rafId);
      if (timerId !== 0) window.clearTimeout(timerId);
    };
  }, [open, cacheKey, pose, eventTitle]);

  return (
    <>
      <button
        type="button"
        onClick={() => setOpen(true)}
        className={cn(
          "group relative block aspect-video w-full overflow-hidden rounded-lg border border-border/70 bg-gradient-to-b from-sky-950/60 via-slate-900 to-slate-950 text-left focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring",
          className
        )}
        aria-label={`Open 360° view from ${sectionName}`}
      >
        {renderPreviewBody(captureFailed, displayUrl, sectionName)}

        <div className="pointer-events-none absolute inset-x-0 bottom-0 flex items-center justify-between gap-2 bg-gradient-to-t from-black/80 via-black/35 to-transparent px-2.5 pt-7 pb-2">
          <div className="flex min-w-0 items-center gap-1.5">
            <span className="inline-flex shrink-0 items-center gap-1 rounded-full bg-black/65 px-2 py-0.5 text-[10px] font-bold text-white ring-1 ring-white/25 backdrop-blur-xs">
              360°
            </span>
            <span className="truncate text-[11px] font-semibold text-white/95">Section View</span>
          </div>
          <span className="inline-flex shrink-0 items-center gap-1 rounded-full bg-white/15 px-2 py-0.5 text-[10px] font-semibold text-white backdrop-blur-xs transition-colors group-hover:bg-white/25">
            <Maximize2 className="h-3 w-3" />
            Explore
          </span>
        </div>
      </button>

      <SeatViewModal
        open={open}
        onOpenChange={setOpen}
        sectionName={sectionName}
        eventTitle={eventTitle}
        venueName={venueName}
        pose={pose}
      />
    </>
  );
}
