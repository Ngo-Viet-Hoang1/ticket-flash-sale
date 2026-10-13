import { Suspense } from "react";
import type { Metadata } from "next";
import { Shield } from "lucide-react";
import { AdminLoginForm } from "@/features/auth";
import { Card, CardDescription, CardHeader, CardTitle } from "@/shared/ui/card";
import { Skeleton } from "@/shared/ui/skeleton";

export const metadata: Metadata = {
  title: "Admin Sign In | Chaotic Star Sea",
  description: "Administrator portal for Chaotic Star Sea.",
};

export default function AdminLoginPage() {
  return (
    <Card className="w-full max-w-md rounded-lg border-border shadow-sm">
      <CardHeader className="space-y-1 pb-4">
        <div className="flex items-center gap-1.5 text-xs font-medium text-muted-foreground">
          <Shield className="h-3.5 w-3.5 text-primary" />
          <span>Admin Portal</span>
        </div>
        <CardTitle className="text-2xl font-bold tracking-tight">
          Admin Sign In
        </CardTitle>
        <CardDescription>
          Sign in with an administrator account.
        </CardDescription>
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
        <AdminLoginForm />
      </Suspense>
    </Card>
  );
}
