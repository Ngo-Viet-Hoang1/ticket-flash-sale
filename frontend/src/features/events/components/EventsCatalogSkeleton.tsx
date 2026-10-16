import { Skeleton } from "@/shared/ui/skeleton";

export function EventsCatalogSkeleton() {
  return (
    <div className="space-y-3">
      {Array.from({ length: 6 }).map((_, index) => (
        <div
          key={index}
          className="flex flex-col items-start justify-between gap-4 overflow-hidden rounded-lg border border-border bg-card p-4 sm:p-5 md:flex-row md:items-center"
        >
          <div className="flex w-full min-w-0 flex-1 items-center gap-3.5 sm:gap-4">
            <Skeleton className="h-16 w-14 shrink-0 rounded-md" />
            <Skeleton className="hidden h-16 w-24 shrink-0 rounded-lg sm:block lg:hidden xl:block" />
            <div className="min-w-0 flex-1 space-y-2">
              <div className="flex items-center gap-2">
                <Skeleton className="h-4 w-12" />
                <Skeleton className="h-5 w-24 rounded-md" />
                <Skeleton className="h-4 w-14 rounded-md" />
              </div>
              <Skeleton className="h-5 w-3/4 max-w-md" />
              <Skeleton className="h-3.5 w-1/2 max-w-xs" />
            </div>
          </div>

          <div className="flex w-full shrink-0 items-center justify-between gap-4 border-t border-border/70 pt-3 md:w-auto md:justify-end md:border-t-0 md:pt-0">
            <div className="space-y-1 md:text-right">
              <Skeleton className="h-3 w-8 md:ml-auto" />
              <Skeleton className="h-6 w-14 md:ml-auto" />
            </div>
            <Skeleton className="h-9 w-28 rounded-md" />
          </div>
        </div>
      ))}
    </div>
  );
}
