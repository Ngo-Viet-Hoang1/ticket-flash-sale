"use client";

import { useCallback, useEffect, useRef, useState } from "react";

export interface UseCountdownOptions {
  targetIso: string;
  /** `serverTime - clientNow` in ms (defaults to 0 when `serverTime` is also omitted). */
  clockOffsetMs?: number;
  /** Optional backend `serverTime` ISO string used to derive skew when `clockOffsetMs` is omitted. */
  serverTime?: string;
  onZero?: () => void;
  maxRetries?: number;
  jitterMs?: number;
  retryBackoffMs?: number;
}

export interface UseCountdownResult {
  remainingMs: number | null;
  isExpired: boolean;
  isExhausted: boolean;
  resetRetries: () => void;
}

export function useCountdown({
  targetIso,
  clockOffsetMs,
  serverTime,
  onZero,
  maxRetries = 1,
  jitterMs = 0,
  retryBackoffMs = 0,
}: UseCountdownOptions): UseCountdownResult {
  const [remainingMs, setRemainingMs] = useState<number | null>(null);
  const [attempt, setAttempt] = useState(0);
  const onZeroRef = useRef(onZero);

  useEffect(() => {
    onZeroRef.current = onZero;
  });

  useEffect(() => {
    const targetMs = Date.parse(targetIso);
    if (Number.isNaN(targetMs)) return;

    const parsedServer = serverTime ? Date.parse(serverTime) : Number.NaN;
    const skewMs = clockOffsetMs ?? (Number.isNaN(parsedServer) ? 0 : parsedServer - Date.now());

    const update = () => {
      const left = Math.max(0, targetMs - (Date.now() + skewMs));
      setRemainingMs(left);
      if (left === 0) clearInterval(timer);
    };

    const timer = setInterval(update, 1000);
    update();

    return () => clearInterval(timer);
  }, [targetIso, clockOffsetMs, serverTime]);

  const isExpired = remainingMs === 0;
  const isExhausted = attempt >= maxRetries;

  useEffect(() => {
    if (!isExpired || isExhausted) return;
    const delay = Math.random() * jitterMs + attempt * retryBackoffMs;
    const id = setTimeout(() => {
      onZeroRef.current?.();
      setAttempt((a) => a + 1);
    }, delay);
    return () => clearTimeout(id);
  }, [isExpired, isExhausted, attempt, jitterMs, retryBackoffMs]);

  const resetRetries = useCallback(() => {
    setAttempt(0);
  }, []);

  return { remainingMs, isExpired, isExhausted, resetRetries };
}
