import { Suspense } from "react";
import { CheckoutView } from "@/features/orders/components/CheckoutView";

async function CheckoutContent({ params }: { params: Promise<{ orderId: string }> }) {
  const { orderId } = await params;
  return <CheckoutView orderId={orderId} />;
}

export default function CheckoutPage({ params }: { params: Promise<{ orderId: string }> }) {
  return (
    <Suspense fallback={<div className="p-8 text-center text-xs text-muted-foreground">Loading checkout...</div>}>
      <CheckoutContent params={params} />
    </Suspense>
  );
}
