import { Suspense } from "react";
import type { Metadata } from "next";
import { LoginForm } from "@/features/auth";
import { Card, CardDescription, CardHeader, CardTitle } from "@/shared/ui/card";
import { Skeleton } from "@/shared/ui/skeleton";

export const metadata: Metadata = {
  title: "Sign In | Chaotic Star Sea",
  description: "Sign in to book tickets and view your passes.",
};

export default function LoginPage() {
  return (
    <Card className="w-full max-w-md rounded-lg border-border shadow-sm">
      <CardHeader className="space-y-1 pb-4">
        <CardTitle className="text-2xl font-bold tracking-tight">
          Sign In
        </CardTitle>
        <CardDescription>Book tickets and manage your passes.</CardDescription>
      </CardHeader>

      <Suspense
        fallback={
          <div className="space-y-3 px-6 pb-6">
            <Skeleton className="h-11 w-full" />
            <Skeleton className="h-11 w-full" />
            <Skeleton className="h-11 w-full" />
          </div>
        }
      >
        <LoginForm />
      </Suspense>
    </Card>
  );
}
