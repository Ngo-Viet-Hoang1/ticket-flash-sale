"use client";

import { Suspense } from "react";
import Link from "next/link";
import { usePathname, useSearchParams } from "next/navigation";
import { cn } from "@/shared/lib/utils";
import { useRequireAuth } from "@/shared/hooks/useRequireAuth";
import { Button } from "@/shared/ui/button";
import { Skeleton } from "@/shared/ui/skeleton";
import { useInfiniteOrdersQuery } from "../api/ordersQueries";
import { CUSTOMER_ORDER_FILTERS, ORDER_STATUSES, type OrderStatus } from "../types";
import { OrderCard } from "./OrderCard";
import { ORDER_STATUS_UI } from "./OrderStatusBadge";

function parseStatus(value: string | null): OrderStatus | undefined {
  return ORDER_STATUSES.find((s) => s === value);
}

function OrdersList() {
  const searchParams = useSearchParams();
  const pathname = usePathname();
  const status = parseStatus(searchParams.get("status"));
  const { data, isLoading, isError, refetch, fetchNextPage, hasNextPage, isFetchingNextPage } =
    useInfiniteOrdersQuery(status);

  const setStatus = (next: OrderStatus | undefined) => {
    const params = new URLSearchParams(searchParams.toString());
    if (next) params.set("status", next);
    else params.delete("status");
    const qs = params.toString();
    window.history.replaceState(null, "", qs ? `${pathname}?${qs}` : pathname);
  };

  const orders = data?.pages.flatMap((p) => p.items) ?? [];

  const renderBody = () => {
    if (isLoading) return <Skeleton className="h-40 w-full" />;
    if (isError) {
      return (
        <div className="space-y-2 py-12 text-center text-xs text-muted-foreground">
          <p>Unable to load your orders.</p>
          <Button size="sm" variant="outline" onClick={() => void refetch()}>
            Try again
          </Button>
        </div>
      );
    }
    if (orders.length === 0) {
      return (
        <div className="space-y-2 py-12 text-center text-xs text-muted-foreground">
          {status ? (
            <>
              <p>No {ORDER_STATUS_UI[status].label.toLowerCase()} orders.</p>
              <Button size="sm" variant="outline" onClick={() => setStatus(undefined)}>
                Show all orders
              </Button>
            </>
          ) : (
            <>
              <p>No orders found.</p>
              <Button asChild size="sm">
                <Link href="/">Browse events</Link>
              </Button>
            </>
          )}
        </div>
      );
    }
    return (
      <div className="space-y-3">
        {orders.map((order) => (
          <OrderCard key={order.orderId} order={order} />
        ))}
        {hasNextPage && (
          <div className="flex justify-center pt-2">
            <Button variant="outline" onClick={() => void fetchNextPage()} disabled={isFetchingNextPage}>
              {isFetchingNextPage ? "Loading..." : "Load More"}
            </Button>
          </div>
        )}
      </div>
    );
  };

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap gap-1.5">
        {[undefined, ...CUSTOMER_ORDER_FILTERS].map((s) => (
          <button
            key={s ?? "all"}
            type="button"
            onClick={() => setStatus(s)}
            className={cn(
              "rounded-md px-2.5 py-1 text-xs font-semibold transition-colors",
              s === status
                ? "bg-primary text-primary-foreground shadow-xs"
                : "border border-border bg-card text-muted-foreground hover:text-foreground",
            )}
          >
            {s ? ORDER_STATUS_UI[s].label : "All"}
          </button>
        ))}
      </div>
      {renderBody()}
    </div>
  );
}

export function MyOrdersView() {
  const isAuthed = useRequireAuth();

  return (
    <div className="mx-auto max-w-3xl space-y-4 px-4 py-8 sm:px-6">
      <h1 className="text-2xl font-extrabold tracking-tight text-foreground">My Orders</h1>
      {isAuthed ? (
        <Suspense fallback={<Skeleton className="h-40 w-full" />}>
          <OrdersList />
        </Suspense>
      ) : (
        <Skeleton className="h-40 w-full" />
      )}
    </div>
  );
}
