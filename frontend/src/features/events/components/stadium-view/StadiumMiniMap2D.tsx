"use client";

import { useId, type RefObject } from "react";
import { cn } from "@/shared/lib/utils";
import { SECTION_BLOCKS } from "../../config/stadiumLayout";

const CONE_RADIUS = 148;

export function buildMiniMapConePath(sectionName: string, yaw: number, fovDeg: number): string {
  const geo = SECTION_BLOCKS[sectionName];
  if (!geo) return "";

  const ox = geo.x + geo.size / 2;
  const oy = geo.y + geo.size / 2;

  // Three.js 'YXZ' yaw = atan2(-dx, -dz) maps to SVG (+x right, +y down) via (-sin(yaw), -cos(yaw))
  const fx = -Math.sin(yaw);
  const fy = -Math.cos(yaw);
  const halfRad = ((fovDeg * Math.PI) / 180) * 0.5;
  const cosH = Math.cos(halfRad);
  const sinH = Math.sin(halfRad);

  const lx = ox + CONE_RADIUS * (fx * cosH + fy * sinH);
  const ly = oy + CONE_RADIUS * (-fx * sinH + fy * cosH);
  const rx = ox + CONE_RADIUS * (fx * cosH - fy * sinH);
  const ry = oy + CONE_RADIUS * (fx * sinH + fy * cosH);

  return `M ${ox.toFixed(1)} ${oy.toFixed(1)} L ${lx.toFixed(1)} ${ly.toFixed(1)} A ${CONE_RADIUS} ${CONE_RADIUS} 0 0 1 ${rx.toFixed(1)} ${ry.toFixed(1)} Z`;
}

export interface StadiumMiniMap2DProps {
  activeSectionName: string;
  conePathRef?: RefObject<SVGPathElement | null>;
  initialConePath?: string;
  className?: string;
}

export function StadiumMiniMap2D({
  activeSectionName,
  conePathRef,
  initialConePath,
  className,
}: StadiumMiniMap2DProps) {
  const rawId = useId();
  const coneGradId = `fov-cone-grad-${rawId.replace(/:/g, "")}`;
  const activeGeo = SECTION_BLOCKS[activeSectionName];
  const originX = activeGeo ? activeGeo.x + activeGeo.size / 2 : 400;
  const originY = activeGeo ? activeGeo.y + activeGeo.size / 2 : 250;

  return (
    <div
      className={cn(
        "flex items-center justify-center rounded-xl border border-slate-600/60 bg-slate-900/65 p-1.5",
        className
      )}
    >
      <svg
        viewBox="64 4 672 492"
        className="h-auto max-h-full w-full max-w-[640px] select-none"
        role="img"
        aria-label={`2D stadium map highlighting ${activeSectionName}`}
      >
        <defs>
          <radialGradient id={coneGradId} gradientUnits="userSpaceOnUse" cx={originX} cy={originY} r={CONE_RADIUS}>
            <stop offset="0%" stopColor="#fde68a" stopOpacity="0.55" />
            <stop offset="55%" stopColor="#fbbf24" stopOpacity="0.25" />
            <stop offset="100%" stopColor="#f59e0b" stopOpacity="0.03" />
          </radialGradient>
        </defs>

        <rect x="84" y="30" width="632" height="440" rx="22" fill="none" className="stroke-slate-500/80 stroke-[1.75px]" />

        <g className="pointer-events-none">
          <rect x="230" y="150" width="340" height="200" rx="4" fill="#15803d" className="stroke-emerald-950/80 stroke-2" />
          <g className="fill-none stroke-white/75 stroke-[1.5px]">
            <rect x="244" y="162" width="312" height="176" rx="3" />
            <line x1="400" y1="162" x2="400" y2="338" />
            <circle cx="400" cy="250" r="32" />
            <rect x="244" y="206" width="34" height="88" />
            <rect x="522" y="206" width="34" height="88" />
          </g>
        </g>

        {Object.entries(SECTION_BLOCKS).map(([sectionName, geo]) => (
          <rect
            key={sectionName}
            x={geo.x}
            y={geo.y}
            width={geo.size}
            height={geo.size}
            rx={4}
            className={cn(
              "transition-colors",
              sectionName === activeSectionName
                ? "fill-amber-400 stroke-white stroke-[2.25px]"
                : "fill-slate-700/85 stroke-slate-500/70 stroke-[1px]"
            )}
          />
        ))}

        <path
          ref={conePathRef}
          d={initialConePath ?? ""}
          fill={`url(#${coneGradId})`}
          stroke="rgba(251, 191, 36, 0.65)"
          strokeWidth={2.25}
          className="pointer-events-none"
        />

        {activeGeo ? (
          <g className="pointer-events-none">
            <rect
              x={activeGeo.x - 3.5}
              y={activeGeo.y - 3.5}
              width={activeGeo.size + 7}
              height={activeGeo.size + 7}
              rx={7}
              fill="none"
              stroke="rgba(251, 191, 36, 0.35)"
              strokeWidth={5}
            />
            <rect
              x={activeGeo.x - 2}
              y={activeGeo.y - 2}
              width={activeGeo.size + 4}
              height={activeGeo.size + 4}
              rx={6}
              fill="none"
              stroke="rgba(251, 191, 36, 0.95)"
              strokeWidth={2.5}
            />
            <circle cx={originX} cy={originY} r={6.5} fill="#ffffff" stroke="#d97706" strokeWidth={2.5} />
          </g>
        ) : null}
      </svg>
    </div>
  );
}
