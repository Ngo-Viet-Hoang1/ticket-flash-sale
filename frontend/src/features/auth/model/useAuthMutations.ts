import { useMutation, useQueryClient } from "@tanstack/react-query";
import { toast } from "sonner";
import type { MutationCallbacks } from "@/shared/api";
import { useAuthStore } from "@/shared/stores/useAuthStore";
import type { AuthResponse, UserProfile } from "@/shared/types";
import { authApi, type LoginRequest, type RegisterRequest } from "../api/authApi";
import { authKeys } from "../api/authQueries";

export function useRegisterMutation(options?: MutationCallbacks<UserProfile>) {
  return useMutation({
    mutationFn: (payload: RegisterRequest) => authApi.register(payload),
    onSuccess: (user) => {
      toast.success("Account created successfully! Please sign in.");
      options?.onSuccess?.(user);
    },
    onError: (error) => {
      options?.onError?.(error);
    },
  });
}

export function useLoginMutation(options?: MutationCallbacks<UserProfile>) {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (payload: LoginRequest) => authApi.login(payload),
    onSuccess: (session: AuthResponse) => {
      useAuthStore.getState().setAuth(session.user, session.accessToken);
      queryClient.setQueryData(authKeys.currentUser(), session.user);
      toast.success(`Welcome back, ${session.user.fullName}!`);
      options?.onSuccess?.(session.user);
    },
    onError: (error) => {
      options?.onError?.(error);
    },
  });
}

export function useGoogleLoginMutation(options?: MutationCallbacks<UserProfile>) {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (idToken: string) => authApi.googleLogin(idToken),
    onSuccess: (session: AuthResponse) => {
      useAuthStore.getState().setAuth(session.user, session.accessToken);
      queryClient.setQueryData(authKeys.currentUser(), session.user);
      toast.success(`Welcome back, ${session.user.fullName}!`);
      options?.onSuccess?.(session.user);
    },
    onError: (error) => {
      options?.onError?.(error);
    },
  });
}

export function useAdminLoginMutation(options?: MutationCallbacks<UserProfile>) {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (payload: LoginRequest) => authApi.adminLogin(payload),
    onSuccess: (session: AuthResponse) => {
      useAuthStore.getState().setAuth(session.user, session.accessToken);
      queryClient.setQueryData(authKeys.currentUser(), session.user);
      toast.success(`Signed in to Admin Portal (${session.user.fullName}).`);
      options?.onSuccess?.(session.user);
    },
    onError: (error) => {
      options?.onError?.(error);
    },
  });
}

export function useLogoutMutation(options?: MutationCallbacks<void>) {
  const queryClient = useQueryClient();

  const cleanupClientSession = () => {
    useAuthStore.getState().clearAuth();
    queryClient.removeQueries({ queryKey: authKeys.all });
  };

  return useMutation({
    mutationFn: () => authApi.logout(),
    meta: {
      suppressToast: true,
    },
    onSuccess: () => {
      cleanupClientSession();
      toast.info("You have been signed out.");
      options?.onSuccess?.();
    },
    onError: (error) => {
      cleanupClientSession();
      options?.onError?.(error);
    },
  });
}
