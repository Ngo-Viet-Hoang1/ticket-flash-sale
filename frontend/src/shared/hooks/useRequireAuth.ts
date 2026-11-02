"use client";

import { useEffect } from "react";
import { useRouter } from "next/navigation";
import { sessionHint } from "@/shared/lib/sessionHint";
import { useAuthStore } from "@/shared/stores/useAuthStore";

/**
 * Redirects to `/login?redirect=<current path>` once session bootstrap finishes without a user.
 * Returns `true` only when a user is authenticated.
 */
export function useRequireAuth(): boolean {
  const router = useRouter();
  const isAuthed = useAuthStore((s) => s.user !== null);

  useEffect(() => {
    const check = () => {
      if (useAuthStore.getState().user) return;
      if (sessionHint.hasSession()) return; // silent refresh still in flight
      const target = `${window.location.pathname}${window.location.search}`;
      router.replace(`/login?redirect=${encodeURIComponent(target)}`);
    };
    check();
    return useAuthStore.subscribe(check);
  }, [router]);

  return isAuthed;
}
