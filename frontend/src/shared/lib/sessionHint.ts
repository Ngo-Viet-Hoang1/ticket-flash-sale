const SESSION_HINT_KEY = "ticketflash_has_session";

/**
 * Synchronous session hint stored in localStorage.
 * Prevents UI layout flickering during initial hydration before server session verification.
 */
export const sessionHint = {
  hasSession: (): boolean => {
    try {
      return typeof window !== "undefined" && localStorage.getItem(SESSION_HINT_KEY) === "true";
    } catch {
      return false;
    }
  },
  setSession: (): void => {
    try {
      if (typeof window !== "undefined") {
        localStorage.setItem(SESSION_HINT_KEY, "true");
      }
    } catch {
      // Ignore storage errors in private browsing modes
    }
  },
  clearSession: (): void => {
    try {
      if (typeof window !== "undefined") {
        localStorage.removeItem(SESSION_HINT_KEY);
      }
    } catch {
      // Ignore storage errors
    }
  },
};
