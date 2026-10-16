import { Card } from "@/shared/ui/card";
import { Skeleton } from "@/shared/ui/skeleton";

export function EventDetailsSkeleton() {
  return (
    <div className="container mx-auto max-w-7xl space-y-3 px-4 py-3 sm:px-6">
      <Card className="border-border/80 bg-card px-3.5 py-2.5 shadow-xs">
        <div className="flex items-center justify-between gap-3">
          <div className="flex min-w-0 flex-1 flex-wrap items-center gap-2.5">
            <Skeleton className="h-5 w-52 sm:w-72" />
            <Skeleton className="h-5 w-20 rounded-md" />
            <Skeleton className="h-4 w-44" />
          </div>
          <Skeleton className="h-7 w-16 shrink-0 rounded-md" />
        </div>
      </Card>

      <div className="grid grid-cols-1 gap-4 lg:grid-cols-[340px_1fr] lg:items-start">
        <Card className="order-2 overflow-hidden border-border/80 bg-card shadow-sm lg:order-1">
          <div className="space-y-2 border-b border-border/60 bg-muted/20 p-3">
            <div className="flex flex-wrap gap-1.5">
              {[0, 1, 2, 3].map((i) => (
                <Skeleton key={i} className="h-6 w-20 rounded-md" />
              ))}
            </div>
            <Skeleton className="h-3.5 w-20" />
          </div>

          <div className="divide-y divide-border/50">
            {[0, 1, 2, 3, 4, 5].map((i) => (
              <div key={i} className="flex items-center justify-between gap-3 px-3.5 py-2.5">
                <div className="space-y-1.5">
                  <Skeleton className="h-4 w-40" />
                  <Skeleton className="h-3 w-20" />
                </div>
                <Skeleton className="h-5 w-12" />
              </div>
            ))}
          </div>
        </Card>

        <Card className="order-1 border-border/80 bg-card p-3 shadow-sm lg:order-2">
          <Skeleton className="mb-1.5 h-8 w-full rounded-lg" />
          <Skeleton className="h-[340px] w-full rounded-lg lg:h-[calc(100vh-14.5rem)] lg:max-h-[480px]" />
        </Card>
      </div>
    </div>
  );
}
