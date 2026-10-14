"use client";

import { useEffect } from "react";
import { authApi } from "@/features/auth";
import { sessionHint } from "@/shared/lib/sessionHint";
import { useAuthStore } from "@/shared/stores/useAuthStore";
import { initAuthInterceptors } from "./initAuthInterceptors";

let didBootstrap = false;

export function AuthInitializer({ children }: { children: React.ReactNode }) {
  useEffect(() => {
    initAuthInterceptors();

    if (didBootstrap) return;
    didBootstrap = true;

    if (useAuthStore.getState().isAuthenticated || !sessionHint.hasSession()) {
      return;
    }

    authApi
      .refresh()
      .then((session) => {
        useAuthStore.getState().setAuth(session.user, session.accessToken);
      })
      .catch(() => {
        useAuthStore.getState().clearAuth();
      });
  }, []);

  return <>{children}</>;
}
