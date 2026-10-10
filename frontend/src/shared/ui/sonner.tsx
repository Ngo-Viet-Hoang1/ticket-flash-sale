"use client";

import { Toaster as Sonner, type ToasterProps } from "sonner";

export const Toaster = ({ ...props }: ToasterProps) => {
  return (
    <Sonner
      className="toaster group"
      toastOptions={{
        classNames: {
          toast:
            "group toast group-[.toaster]:bg-[var(--color-card)] group-[.toaster]:text-white group-[.toaster]:border-[var(--color-border)] group-[.toaster]:shadow-2xl group-[.toaster]:rounded-xl text-xs",
          description: "group-[.toast]:text-[var(--color-muted-foreground)]",
          actionButton:
            "group-[.toast]:bg-[var(--color-primary)] group-[.toast]:text-[var(--color-primary-foreground)]",
          cancelButton:
            "group-[.toast]:bg-[var(--color-secondary)] group-[.toast]:text-[var(--color-muted-foreground)]",
          error:
            "group-[.toast]:border-red-500/40 group-[.toast]:bg-red-950/20 group-[.toast]:text-red-400",
          success:
            "group-[.toast]:border-emerald-500/40 group-[.toast]:bg-emerald-950/20 group-[.toast]:text-emerald-400",
        },
      }}
      {...props}
    />
  );
};
