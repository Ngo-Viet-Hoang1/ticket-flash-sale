import { Suspense } from "react";
import type { Metadata } from "next";
import { RegisterForm } from "@/features/auth";
import { Card, CardDescription, CardHeader, CardTitle } from "@/shared/ui/card";
import { Skeleton } from "@/shared/ui/skeleton";

export const metadata: Metadata = {
  title: "Create Account | Chaotic Star Sea",
  description: "Create an account to reserve seats and receive e-tickets.",
};

export default function RegisterPage() {
  return (
    <Card className="w-full max-w-md rounded-lg border-border shadow-sm">
      <CardHeader className="space-y-1 pb-4">
        <CardTitle className="text-2xl font-bold tracking-tight">
          Create Account
        </CardTitle>
        <CardDescription>
          Reserve seats and manage your e-tickets.
        </CardDescription>
      </CardHeader>

      <Suspense
        fallback={
          <div className="space-y-3 px-6 pb-6">
            <Skeleton className="h-11 w-full" />
            <Skeleton className="h-11 w-full" />
            <Skeleton className="h-11 w-full" />
            <Skeleton className="h-11 w-full" />
          </div>
        }
      >
        <RegisterForm />
      </Suspense>
    </Card>
  );
}
