import { useAuthStore } from '@/shared/stores/useAuthStore';
import {
  registerSessionExpiredHandler,
  registerTokenGetter,
  registerTokenRefreshHandler,
  api,
} from '@/shared/api';
import type { AuthResponse } from '@/shared/types';

let isInitialized = false;

export const initAuthInterceptors = () => {
  if (isInitialized) return;
  isInitialized = true;

  registerTokenGetter(() => useAuthStore.getState().accessToken);

  registerTokenRefreshHandler(async () => {
    try {
      // Calls backend refresh endpoint via HttpOnly cookie
      const res = await api.post<AuthResponse>('/v1/auth/refresh', undefined, {
        _skipAuthRefresh: true,
      });
      useAuthStore.getState().setAuth(res.user, res.accessToken);
      return res.accessToken;
    } catch {
      useAuthStore.getState().clearAuth();
      return null;
    }
  });

  registerSessionExpiredHandler(() => {
    useAuthStore.getState().clearAuth();
  });
};
