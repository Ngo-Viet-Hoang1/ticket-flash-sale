"use client";

import { useEffect } from "react";
import Link from "next/link";
import { AlertTriangle, RotateCcw, ArrowLeft } from "lucide-react";
import { Button } from "@/shared/ui/button";

interface ErrorProps {
  error: Error & { digest?: string };
  reset: () => void;
}

export default function EventDetailError({ error, reset }: ErrorProps) {
  useEffect(() => {
    console.error("[EventDetailError]", error);
  }, [error]);

  return (
    <div className="container mx-auto flex min-h-[55vh] max-w-lg flex-col items-center justify-center px-4 py-16 text-center">
      <div className="flex h-14 w-14 items-center justify-center rounded-2xl bg-destructive/10 text-destructive">
        <AlertTriangle className="h-7 w-7" />
      </div>

      <h2 className="mt-4 text-xl font-bold tracking-tight text-foreground sm:text-2xl">
        Unable to Load Event
      </h2>
      <p className="mt-2 text-xs leading-relaxed text-muted-foreground sm:text-sm">
        {error.message ||
          "An unexpected error occurred while fetching the event schedule. Please try again or return to the events catalog."}
      </p>

      <div className="mt-6 flex flex-wrap items-center justify-center gap-3">
        <Button
          type="button"
          variant="outline"
          size="sm"
          onClick={() => reset()}
          className="gap-2 text-xs font-semibold"
        >
          <RotateCcw className="h-3.5 w-3.5" />
          <span>Try Again</span>
        </Button>

        <Button asChild size="sm" className="gap-2 text-xs font-semibold">
          <Link href="/">
            <ArrowLeft className="h-3.5 w-3.5" />
            <span>Back to Events</span>
          </Link>
        </Button>
      </div>
    </div>
  );
}
