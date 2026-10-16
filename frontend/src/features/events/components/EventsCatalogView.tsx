"use client";

import { useMemo } from "react";
import { AlertCircle, ArrowDown, Loader2, RefreshCw } from "lucide-react";
import { cn } from "@/shared/lib/utils";
import { Button } from "@/shared/ui/button";
import { useInfiniteEventsQuery } from "../api/eventsQueries";
import { useEventFilters } from "../hooks/useEventFilters";
import { EventsFilterToolbar } from "./EventsFilterToolbar";
import { EventCard } from "./EventCard";
import { EventsCatalogSkeleton } from "./EventsCatalogSkeleton";

interface EventsCatalogViewProps {
  sidebar?: React.ReactNode;
}

export function EventsCatalogView({ sidebar }: EventsCatalogViewProps) {
  const filters = useEventFilters();
  const { queryParams, hasActiveFilters, clearFilters } = filters;

  const {
    data,
    isLoading,
    isFetching,
    isError,
    error,
    refetch,
    hasNextPage,
    fetchNextPage,
    isFetchingNextPage,
  } = useInfiniteEventsQuery(queryParams);

  const events = useMemo(
    () => data?.pages.flatMap((page) => page.items) ?? [],
    [data]
  );

  const renderContent = () => {
    if (isLoading) {
      return <EventsCatalogSkeleton />;
    }

    if (isError) {
      return (
        <div className="flex flex-col items-center justify-center rounded-xl border border-destructive/20 bg-destructive/10 p-10 text-center">
          <AlertCircle className="mb-3 h-10 w-10 text-destructive" />
          <h2 className="text-base font-bold text-destructive">Failed to load events</h2>
          <p className="mt-1 max-w-md text-xs text-muted-foreground">
            {error instanceof Error ? error.message : "An error occurred while connecting to the server."}
          </p>
          <Button type="button" variant="outline" size="sm" onClick={() => refetch()} className="mt-4">
            <RefreshCw className="mr-2 h-3.5 w-3.5" />
            Try again
          </Button>
        </div>
      );
    }

    if (events.length === 0) {
      return (
        <div className="rounded-xl border border-border bg-card p-12 text-center">
          <p className="text-sm font-medium text-foreground">No events found matching your criteria.</p>
          <p className="mt-1 text-xs text-muted-foreground">
            Try choosing a different date range, clearing your search, or switching categories.
          </p>
          {hasActiveFilters && (
            <Button type="button" variant="outline" size="sm" onClick={clearFilters} className="mt-4 text-xs">
              Clear all filters
            </Button>
          )}
        </div>
      );
    }

    return (
      <>
        <ul role="list" aria-label="Events catalog" className="space-y-3">
          {events.map((event) => (
            <li key={event.id}>
              <EventCard event={event} />
            </li>
          ))}
        </ul>

        {hasNextPage && (
          <div className="flex justify-center pt-6 pb-2">
            <Button
              type="button"
              variant="outline"
              disabled={isFetchingNextPage}
              onClick={() => fetchNextPage()}
              aria-label="Load more events"
              className="min-w-32 px-6 text-xs"
            >
              {isFetchingNextPage ? (
                <Loader2 className="h-4 w-4 animate-spin text-primary" aria-label="Loading" />
              ) : (
                <>
                  <span>Load more</span>
                  <ArrowDown className="ml-1.5 h-4 w-4 text-primary" />
                </>
              )}
            </Button>
          </div>
        )}
      </>
    );
  };

  return (
    <div id="events-catalog">
      <div className="mx-auto max-w-7xl space-y-6 px-4 py-8 sm:px-6 lg:px-8">
        <EventsFilterToolbar filters={filters} />

        <div className="grid grid-cols-1 gap-8 lg:grid-cols-12 items-start">
          <div className={cn("space-y-4 lg:min-h-[560px]", sidebar ? "lg:col-span-8" : "lg:col-span-12")}>
            {isFetching && !isLoading && (
              <div className="flex justify-end">
                <Loader2 className="h-4 w-4 animate-spin text-primary" aria-label="Updating" />
              </div>
            )}

            {renderContent()}
          </div>

          {sidebar && <div className="lg:col-span-4">{sidebar}</div>}
        </div>
      </div>
    </div>
  );
}
