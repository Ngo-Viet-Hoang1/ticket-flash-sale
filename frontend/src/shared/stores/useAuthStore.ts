import { create } from 'zustand';
import type { UserProfile } from '@/shared/types';
import { sessionHint } from '@/shared/lib/sessionHint';

interface AuthState {
  user: UserProfile | null;
  accessToken: string | null;
  isAuthenticated: boolean;
  setAuth: (user: UserProfile, token: string) => void;
  setAccessToken: (token: string) => void;
  clearAuth: () => void;
}

export const useAuthStore = create<AuthState>((set) => ({
  user: null,
  accessToken: null,
  isAuthenticated: false,
  setAuth: (user, token) => {
    sessionHint.setSession();
    set({ user, accessToken: token, isAuthenticated: true });
  },
  setAccessToken: (token) => {
    sessionHint.setSession();
    set({ accessToken: token, isAuthenticated: true });
  },
  clearAuth: () => {
    sessionHint.clearSession();
    set({ user: null, accessToken: null, isAuthenticated: false });
  },
}));
