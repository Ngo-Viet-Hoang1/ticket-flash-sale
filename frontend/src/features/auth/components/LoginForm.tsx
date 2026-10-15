"use client";

import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { Loader2 } from "lucide-react";
import { Button } from "@/shared/ui/button";
import { CardContent, CardFooter } from "@/shared/ui/card";
import {
  Form,
  FormControl,
  FormField,
  FormItem,
  FormLabel,
  FormMessage,
} from "@/shared/ui/form";
import { Input } from "@/shared/ui/input";
import { PasswordInput } from "@/shared/ui/password-input";
import { GoogleSignInButton } from "./GoogleSignInButton";
import { useLoginMutation } from "../model/useAuthMutations";
import { loginSchema, type LoginFormValues } from "../schemas/authSchemas";

const IS_DEV = process.env.NODE_ENV === "development";

const DEV_ACCOUNTS = [
  { label: "Fan (USER)", email: "fan.starsea@tfs.vn", password: "Pass@12345" },
  { label: "Organizer (ORGANIZER)", email: "organizer@tfs.vn", password: "Pass@12345" },
] as const;

export function LoginForm() {
  const router = useRouter();
  const searchParams = useSearchParams();

  const redirectParam = searchParams.get("redirect");
  const nextUrl =
    redirectParam?.startsWith("/") && !redirectParam.startsWith("//")
      ? redirectParam
      : "/";
  const isRegistered = searchParams.get("registered") === "true";

  const form = useForm<LoginFormValues>({
    resolver: zodResolver(loginSchema),
    defaultValues: {
      email: searchParams.get("email") ?? "",
      password: "",
    },
  });

  const loginMutation = useLoginMutation({
    onSuccess: () => router.push(nextUrl),
  });

  const isPending = loginMutation.isPending;

  const onSubmit = (values: LoginFormValues) => {
    loginMutation.mutate({
      email: values.email.trim(),
      password: values.password,
    });
  };

  const handleDevQuickLogin = (email: string, password: string) => {
    form.setValue("email", email, { shouldValidate: true });
    form.setValue("password", password, { shouldValidate: true });
    onSubmit({ email, password });
  };

  return (
    <>
      <CardContent className="space-y-4">
        {isRegistered && (
          <div className="rounded-md border border-primary/30 bg-primary/10 px-3.5 py-2.5 text-sm text-primary">
            Account created. Sign in to continue.
          </div>
        )}

        <Form {...form}>
          <form onSubmit={form.handleSubmit(onSubmit)} className="space-y-4" noValidate>
            <FormField
              control={form.control}
              name="email"
              render={({ field }) => (
                <FormItem>
                  <FormLabel>Email</FormLabel>
                  <FormControl>
                    <Input
                      {...field}
                      type="email"
                      autoComplete="email"
                      placeholder="fan.starsea@tfs.vn"
                      disabled={isPending}
                      className="h-11"
                    />
                  </FormControl>
                  <FormMessage />
                </FormItem>
              )}
            />

            <FormField
              control={form.control}
              name="password"
              render={({ field }) => (
                <FormItem>
                  <FormLabel>Password</FormLabel>
                  <FormControl>
                    <PasswordInput
                      {...field}
                      autoComplete="current-password"
                      placeholder="••••••••"
                      disabled={isPending}
                      className="h-11"
                    />
                  </FormControl>
                  <FormMessage />
                </FormItem>
              )}
            />

            <Button type="submit" className="h-11 w-full font-semibold" disabled={isPending}>
              {isPending ? (
                <>
                  <Loader2 className="mr-2 h-4 w-4 animate-spin" />
                  Signing in...
                </>
              ) : (
                "Sign In"
              )}
            </Button>
          </form>
        </Form>

        <div className="relative my-4">
          <div className="absolute inset-0 flex items-center">
            <span className="w-full border-t border-border" />
          </div>
          <div className="relative flex justify-center text-xs uppercase">
            <span className="bg-card px-2 text-muted-foreground">Or continue with</span>
          </div>
        </div>

        <GoogleSignInButton text="signin_with" onSuccess={() => router.push(nextUrl)} />

        {IS_DEV && (
          <div className="space-y-2 border-t border-border pt-4">
            <p className="text-xs font-medium text-muted-foreground">Dev Quick Login</p>
            <div className="grid grid-cols-1 gap-2 sm:grid-cols-2">
              {DEV_ACCOUNTS.map((account) => (
                <Button
                  key={account.email}
                  type="button"
                  variant="outline"
                  size="sm"
                  disabled={isPending}
                  onClick={() => handleDevQuickLogin(account.email, account.password)}
                  className="justify-start truncate text-xs"
                >
                  {account.label}
                </Button>
              ))}
            </div>
          </div>
        )}
      </CardContent>

      <CardFooter className="flex flex-col gap-2 border-t border-border pt-4 text-center text-sm text-muted-foreground">
        <p>
          Don&apos;t have an account?{" "}
          <Link
            href={
              redirectParam
                ? `/register?redirect=${encodeURIComponent(redirectParam)}`
                : "/register"
            }
            className="font-semibold text-primary hover:underline"
          >
            Sign up now
          </Link>
        </p>
      </CardFooter>
    </>
  );
}
