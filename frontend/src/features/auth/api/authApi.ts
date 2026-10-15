import { api } from "@/shared/api";
import type { components } from "@/shared/api/schema";
import type { AuthResponse, UserProfile } from "@/shared/types";

export type RegisterRequest = components["schemas"]["RegisterRequest"];
export type LoginRequest = components["schemas"]["LoginRequest"];

export const authApi = {
  register: (payload: RegisterRequest) =>
    api.post<UserProfile>("/v1/auth/register", payload, { _skipAuthRefresh: true }),

  login: (payload: LoginRequest) =>
    api.post<AuthResponse>("/v1/auth/login", payload, { _skipAuthRefresh: true }),

  googleLogin: (idToken: string) =>
    api.post<AuthResponse>("/v1/auth/google", { idToken }, { _skipAuthRefresh: true }),

  adminLogin: (payload: LoginRequest) =>
    api.post<AuthResponse>("/v1/auth/admin/login", payload, { _skipAuthRefresh: true }),

  refresh: () =>
    api.post<AuthResponse>("/v1/auth/refresh", undefined, { _skipAuthRefresh: true }),

  logout: () =>
    api.post<void>("/v1/auth/logout", undefined, { _skipAuthRefresh: true }),

  getMe: () => api.get<UserProfile>("/v1/auth/me"),
};
