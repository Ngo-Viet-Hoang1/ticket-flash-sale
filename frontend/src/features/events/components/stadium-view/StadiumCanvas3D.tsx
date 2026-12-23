"use client";

import { useEffect, useRef, useState, type RefObject } from "react";
import { Loader2 } from "lucide-react";
import { cn } from "@/shared/lib/utils";
import type { SeatCameraPose } from "./stadiumCamera";
import {
  acquireStadiumEngine, applyPoseToCamera, attachStadiumCanvas, bakeSeatCubemap,
  detachStadiumCanvas, onStadiumContextLost, renderInteractiveFrame, type StadiumEngineInstance,
} from "./stadiumEngine";

export interface StadiumCanvas3DProps {
  pose: SeatCameraPose;
  eventTitle: string;
  onCameraChange?: (yaw: number, pitch: number, fov: number) => void;
  className?: string;
}

const MIN_PITCH_RAD = (-50 * Math.PI) / 180;
const MAX_PITCH_RAD = (55 * Math.PI) / 180;
const MIN_FOV = 38;
const MAX_FOV = 72;
const DAMPING_FACTOR = 0.16;
const DRAG_SENSITIVITY = 0.0042;
const KEY_ROTATE_STEP = 0.085;

const clamp = (value: number, min: number, max: number) => Math.min(Math.max(value, min), max);
const normalizeAngle = (rad: number) => Math.atan2(Math.sin(rad), Math.cos(rad));

interface InteractiveState {
  currentYaw: number; currentPitch: number; currentFov: number;
  targetYaw: number; targetPitch: number; targetFov: number;
  dragging: boolean; activePointerId: number | null; lastX: number; lastY: number;
}

function applyPoseToState(state: InteractiveState, pose: SeatCameraPose): void {
  state.currentYaw = state.targetYaw = pose.defaultYaw;
  state.currentPitch = state.targetPitch = pose.defaultPitch;
  state.currentFov = state.targetFov = pose.defaultFov;
}

function createInteractiveState(pose: SeatCameraPose): InteractiveState {
  const state = { dragging: false, activePointerId: null, lastX: 0, lastY: 0 } as InteractiveState;
  applyPoseToState(state, pose);
  return state;
}

function bindInteractiveControls(
  container: HTMLElement,
  stateRef: RefObject<InteractiveState>,
  poseRef: RefObject<SeatCameraPose>,
  scheduleRender: () => void
): () => void {
  const onPointerDown = (e: PointerEvent) => {
    const s = stateRef.current;
    s.dragging = true;
    s.activePointerId = e.pointerId;
    s.lastX = e.clientX;
    s.lastY = e.clientY;
    try { container.setPointerCapture(e.pointerId); } catch { /* ignore unsupported */ }
    scheduleRender();
  };

  const onPointerMove = (e: PointerEvent) => {
    const s = stateRef.current;
    if (!s.dragging || s.activePointerId !== e.pointerId) return;
    s.targetYaw += (e.clientX - s.lastX) * DRAG_SENSITIVITY;
    s.targetPitch = clamp(s.targetPitch + (e.clientY - s.lastY) * DRAG_SENSITIVITY, MIN_PITCH_RAD, MAX_PITCH_RAD);
    s.lastX = e.clientX;
    s.lastY = e.clientY;
    scheduleRender();
  };

  const endDrag = (e: PointerEvent) => {
    const s = stateRef.current;
    if (s.activePointerId !== e.pointerId) return;
    s.dragging = false;
    s.activePointerId = null;
    try { if (container.hasPointerCapture(e.pointerId)) container.releasePointerCapture(e.pointerId); } catch { /* ignore */ }
    scheduleRender();
  };

  const onWheel = (e: WheelEvent) => {
    e.preventDefault();
    stateRef.current.targetFov = clamp(stateRef.current.targetFov + e.deltaY * 0.035, MIN_FOV, MAX_FOV);
    scheduleRender();
  };

  const onDoubleClick = () => {
    const pose = poseRef.current;
    const s = stateRef.current;
    s.targetYaw = s.currentYaw + normalizeAngle(pose.defaultYaw - s.currentYaw);
    s.targetPitch = pose.defaultPitch;
    s.targetFov = pose.defaultFov;
    scheduleRender();
  };

  const onKeyDown = (e: KeyboardEvent) => {
    const s = stateRef.current;
    if (e.key === "ArrowLeft") s.targetYaw += KEY_ROTATE_STEP;
    else if (e.key === "ArrowRight") s.targetYaw -= KEY_ROTATE_STEP;
    else if (e.key === "ArrowUp") s.targetPitch = clamp(s.targetPitch + KEY_ROTATE_STEP, MIN_PITCH_RAD, MAX_PITCH_RAD);
    else if (e.key === "ArrowDown") s.targetPitch = clamp(s.targetPitch - KEY_ROTATE_STEP, MIN_PITCH_RAD, MAX_PITCH_RAD);
    else return;
    e.preventDefault();
    scheduleRender();
  };

  const listeners: Array<[keyof HTMLElementEventMap, EventListener, AddEventListenerOptions?]> = [
    ["pointerdown", onPointerDown as EventListener],
    ["pointermove", onPointerMove as EventListener],
    ["pointerup", endDrag as EventListener],
    ["pointercancel", endDrag as EventListener],
    ["wheel", onWheel as EventListener, { passive: false }],
    ["dblclick", onDoubleClick as EventListener],
    ["keydown", onKeyDown as EventListener],
  ];
  for (const [ev, fn, opts] of listeners) container.addEventListener(ev, fn, opts);
  return () => { for (const [ev, fn] of listeners) container.removeEventListener(ev, fn); };
}

export function StadiumCanvas3D({ pose, eventTitle, onCameraChange, className }: StadiumCanvas3DProps) {
  const containerRef = useRef<HTMLDivElement | null>(null);
  const [contextError, setContextError] = useState(false);
  const [ready, setReady] = useState(false);

  const engineRef = useRef<StadiumEngineInstance | null>(null);
  const poseRef = useRef(pose);
  const onCameraChangeRef = useRef(onCameraChange);
  const scheduleRenderRef = useRef<(() => void) | null>(null);
  const interactiveRef = useRef<InteractiveState>(createInteractiveState(pose));

  useEffect(() => {
    poseRef.current = pose;
    onCameraChangeRef.current = onCameraChange;
  }, [pose, onCameraChange]);

  useEffect(() => onStadiumContextLost(() => setContextError(true)), []);

  // Singleton engine attach/detach lifecycle (yields 1 rAF so Radix Dialog paints backdrop + loader first)
  useEffect(() => {
    const container = containerRef.current;
    if (!container) return;

    let cancelled = false;
    const attachRafId = window.requestAnimationFrame(() => {
      if (cancelled) return;
      const engine = acquireStadiumEngine(eventTitle);
      if (!engine) {
        queueMicrotask(() => !cancelled && setContextError(true));
        return;
      }

      engineRef.current = engine;
      attachStadiumCanvas(engine, container);

      const initialPose = poseRef.current;
      applyPoseToCamera(engine.camera, initialPose);
      bakeSeatCubemap(engine, initialPose);
      interactiveRef.current = createInteractiveState(initialPose);

      renderInteractiveFrame(engine, true);
      onCameraChangeRef.current?.(initialPose.defaultYaw, initialPose.defaultPitch, initialPose.defaultFov);
      queueMicrotask(() => !cancelled && setReady(true));
      scheduleRenderRef.current?.();
    });

    const resizeObserver = new ResizeObserver(([entry]) => {
      const engine = engineRef.current;
      if (!entry || !engine || engine.activeHost !== container) return;
      const nextW = Math.max(Math.round(entry.contentRect.width), 1);
      const nextH = Math.max(Math.round(entry.contentRect.height), 1);
      engine.camera.aspect = nextW / nextH;
      engine.camera.updateProjectionMatrix();
      engine.renderer.setSize(nextW, nextH, false);
      scheduleRenderRef.current?.();
    });
    resizeObserver.observe(container);

    return () => {
      cancelled = true;
      window.cancelAnimationFrame(attachRafId);
      resizeObserver.disconnect();
      if (engineRef.current) detachStadiumCanvas(engineRef.current, container);
      engineRef.current = null;
    };
  }, [eventTitle]);

  // Apply pose updates without rebuilding the 3D stadium scene
  useEffect(() => {
    const container = containerRef.current;
    const engine = engineRef.current;
    if (!container || !engine || engine.activeHost !== container) return;
    applyPoseToCamera(engine.camera, pose);
    bakeSeatCubemap(engine, pose);
    applyPoseToState(interactiveRef.current, pose);
    onCameraChangeRef.current?.(pose.defaultYaw, pose.defaultPitch, pose.defaultFov);
    scheduleRenderRef.current?.();
  }, [pose]);

  // Demand-driven 60fps damped rAF loop (0% GPU when idle) + interactive controls
  useEffect(() => {
    const container = containerRef.current;
    const engine = engineRef.current;
    if (!ready || contextError || !container || !engine) return;

    let rafId = 0;
    const tick = () => {
      rafId = 0;
      const activeEngine = engineRef.current;
      if (!activeEngine || activeEngine.activeHost !== container) return;

      const s = interactiveRef.current;
      s.currentYaw += (s.targetYaw - s.currentYaw) * DAMPING_FACTOR;
      s.currentPitch += (s.targetPitch - s.currentPitch) * DAMPING_FACTOR;
      s.currentFov += (s.targetFov - s.currentFov) * DAMPING_FACTOR;

      const settled =
        !s.dragging &&
        Math.abs(s.targetYaw - s.currentYaw) <= 0.0004 &&
        Math.abs(s.targetPitch - s.currentPitch) <= 0.0004 &&
        Math.abs(s.targetFov - s.currentFov) <= 0.02;

      if (settled) {
        s.currentYaw = s.targetYaw;
        s.currentPitch = s.targetPitch;
        s.currentFov = s.targetFov;
      }

      activeEngine.camera.rotation.set(s.currentPitch, s.currentYaw, 0, "YXZ");
      if (Math.abs(activeEngine.camera.fov - s.currentFov) > 0.01 || settled) {
        activeEngine.camera.fov = s.currentFov;
        activeEngine.camera.updateProjectionMatrix();
      }

      renderInteractiveFrame(activeEngine, settled);
      onCameraChangeRef.current?.(s.currentYaw, s.currentPitch, s.currentFov);
      if (!settled) rafId = window.requestAnimationFrame(tick);
    };

    const scheduleRender = () => { if (rafId === 0) rafId = window.requestAnimationFrame(tick); };
    scheduleRenderRef.current = scheduleRender;
    scheduleRender();
    const unbindControls = bindInteractiveControls(container, interactiveRef, poseRef, scheduleRender);

    return () => {
      if (rafId !== 0) window.cancelAnimationFrame(rafId);
      scheduleRenderRef.current = null;
      unbindControls();
    };
  }, [ready, contextError]);

  if (contextError) {
    return (
      <div className={cn("flex h-full w-full flex-col items-center justify-center gap-2 bg-slate-950 px-6 text-center text-slate-200", className)}>
        <p className="text-sm font-semibold">3D seat view is unavailable on this device</p>
        <p className="text-xs text-slate-400">WebGL could not be initialized. Use the 2D stadium radar to inspect your section.</p>
      </div>
    );
  }

  return (
    <div className={cn("relative h-full w-full overflow-hidden", className)}>
      <div
        ref={containerRef}
        tabIndex={0}
        aria-label="Interactive 360 degree stadium view. Drag or use arrow keys to look around, scroll to zoom."
        className={cn("h-full w-full touch-none cursor-grab transition-opacity duration-200 focus:outline-none active:cursor-grabbing", ready ? "opacity-100" : "opacity-0")}
      />
      <div
        aria-hidden={ready}
        className={cn("pointer-events-none absolute inset-0 flex items-center justify-center bg-slate-900/95 transition-opacity duration-200", ready ? "opacity-0" : "opacity-100")}
      >
        <div className="inline-flex items-center gap-2.5 rounded-full border border-white/15 bg-slate-950/75 px-4 py-2 text-xs font-medium text-slate-100 shadow-lg backdrop-blur-md">
          <Loader2 className="h-5 w-5 animate-spin text-sky-400" />
          <span>Loading 360° stadium view...</span>
        </div>
      </div>
    </div>
  );
}
