"use client";

import { useEffect, useRef, useState } from "react";

export interface UseCountdownOptions {
  targetIso: string;
  /** `serverTime - clientNow` in ms (defaults to 0 when `serverTime` is also omitted). */
  clockOffsetMs?: number;
  /** Optional backend `serverTime` ISO string used to derive skew when `clockOffsetMs` is omitted. */
  serverTime?: string;
  onZero?: () => void;
  jitterMs?: number;
}

export interface UseCountdownResult {
  remainingMs: number | null;
  isExpired: boolean;
}

export function useCountdown({
  targetIso,
  clockOffsetMs,
  serverTime,
  onZero,
  jitterMs = 0,
}: UseCountdownOptions): UseCountdownResult {
  const [countdown, setCountdown] = useState<{ targetIso: string; remainingMs: number } | null>(
    null,
  );
  const onZeroRef = useRef(onZero);
  const firedRef = useRef(false);

  useEffect(() => {
    onZeroRef.current = onZero;
  });

  useEffect(() => {
    firedRef.current = false;
  }, [targetIso]);

  useEffect(() => {
    const targetMs = Date.parse(targetIso);
    if (Number.isNaN(targetMs)) return;

    const parsedServer = serverTime ? Date.parse(serverTime) : Number.NaN;
    const skewMs = clockOffsetMs ?? (Number.isNaN(parsedServer) ? 0 : parsedServer - Date.now());

    const update = () => {
      const left = Math.max(0, targetMs - (Date.now() + skewMs));
      setCountdown({ targetIso, remainingMs: left });
      if (left === 0) clearInterval(timer);
    };

    const timer = setInterval(update, 1000);
    update();

    return () => clearInterval(timer);
  }, [targetIso, clockOffsetMs, serverTime]);

  const remainingMs = countdown?.targetIso === targetIso ? countdown.remainingMs : null;
  const isExpired = remainingMs === 0;

  useEffect(() => {
    if (!isExpired || firedRef.current) return;
    const delay = jitterMs > 0 ? Math.random() * jitterMs : 0;
    const id = setTimeout(() => {
      if (firedRef.current) return;
      firedRef.current = true;
      onZeroRef.current?.();
    }, delay);
    return () => clearTimeout(id);
  }, [isExpired, jitterMs]);

  return { remainingMs, isExpired };
}
