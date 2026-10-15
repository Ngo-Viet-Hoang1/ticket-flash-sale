"use client";

import { useCallback, useEffect, useRef } from "react";
import Script from "next/script";
import { Button } from "@/shared/ui/button";
import type { UserProfile } from "@/shared/types";
import { useGoogleLoginMutation } from "../model/useAuthMutations";
import { GoogleIcon } from "./GoogleIcon";

interface GoogleSignInButtonProps {
  clientId?: string;
  text?: "signin_with" | "signup_with";
  locale?: string;
  onSuccess?: (user: UserProfile) => void;
}

export function GoogleSignInButton({
  clientId,
  text = "signin_with",
  locale = "en",
  onSuccess,
}: GoogleSignInButtonProps) {
  const containerRef = useRef<HTMLDivElement>(null);
  const activeClientId = clientId || process.env.NEXT_PUBLIC_GOOGLE_CLIENT_ID;
  const { mutate } = useGoogleLoginMutation({ onSuccess });
  const label = text === "signup_with" ? "Sign up with Google" : "Sign in with Google";

  const initGoogle = useCallback(() => {
    if (!activeClientId || !containerRef.current || typeof google === "undefined") return;

    google.accounts.id.initialize({
      client_id: activeClientId,
      callback: (res) => res.credential && mutate(res.credential),
    });

    containerRef.current.innerHTML = "";
    google.accounts.id.renderButton(containerRef.current, {
      type: "standard",
      theme: "outline",
      size: "large",
      text,
      width: 380,
      locale,
    });
  }, [activeClientId, text, locale, mutate]);

  useEffect(() => {
    initGoogle();
  }, [initGoogle]);

  if (!activeClientId) {
    return (
      <Button type="button" variant="outline" disabled className="h-11 w-full gap-2">
        <GoogleIcon className="h-4 w-4" />
        {label}
      </Button>
    );
  }

  return (
    <div className="flex w-full justify-center">
      <Script
        src="https://accounts.google.com/gsi/client"
        strategy="afterInteractive"
        onLoad={initGoogle}
      />
      <div ref={containerRef} className="min-h-11 w-full flex justify-center" />
    </div>
  );
}
