"use client";

import { useEffect } from "react";
import Link from "next/link";
import { AlertTriangle, ArrowLeft, RotateCcw } from "lucide-react";
import { Button } from "@/shared/ui/button";

interface StorefrontErrorProps {
  error: Error & { digest?: string };
  reset: () => void;
}

export default function StorefrontError({ error, reset }: StorefrontErrorProps) {
  useEffect(() => {
    console.error("[StorefrontError]", error);
  }, [error]);

  const description = error.digest
    ? "An unexpected server error occurred. Please try again or return to the events catalog."
    : error.message || "Unable to load this page right now. Please try again.";

  return (
    <div className="container mx-auto flex min-h-[55vh] max-w-lg flex-col items-center justify-center px-4 py-16 text-center">
      <div className="flex h-14 w-14 items-center justify-center rounded-2xl bg-destructive/10 text-destructive">
        <AlertTriangle className="h-7 w-7" />
      </div>

      <h2 className="mt-4 text-xl font-bold tracking-tight text-foreground sm:text-2xl">
        Something Went Wrong
      </h2>
      <p className="mt-2 text-xs leading-relaxed text-muted-foreground sm:text-sm">
        {description}
      </p>

      <div className="mt-6 flex flex-wrap items-center justify-center gap-3">
        <Button type="button" variant="outline" size="sm" onClick={() => reset()} className="gap-2">
          <RotateCcw className="h-3.5 w-3.5" />
          <span>Try Again</span>
        </Button>

        <Button asChild size="sm" className="gap-2">
          <Link href="/">
            <ArrowLeft className="h-3.5 w-3.5" />
            <span>Back to Events</span>
          </Link>
        </Button>
      </div>
    </div>
  );
}
