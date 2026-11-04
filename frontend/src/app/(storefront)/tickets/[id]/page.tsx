import { Suspense } from "react";
import { TicketDetailView } from "@/features/tickets/components/TicketDetailView";

async function TicketDetailContent({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  return <TicketDetailView ticketId={id} />;
}

export default function TicketDetailPage({ params }: { params: Promise<{ id: string }> }) {
  return (
    <Suspense
      fallback={
        <div className="flex min-h-[50vh] items-center justify-center p-8 text-xs text-muted-foreground">
          Loading e-ticket details...
        </div>
      }
    >
      <TicketDetailContent params={params} />
    </Suspense>
  );
}
