import { queryOptions } from "@tanstack/react-query";
import { authApi } from "./authApi";

export const authKeys = {
  all: ["auth"] as const,
  currentUser: () => [...authKeys.all, "me"] as const,
};

export const currentUserQueryOptions = () =>
  queryOptions({
    queryKey: authKeys.currentUser(),
    queryFn: authApi.getMe,
  });
