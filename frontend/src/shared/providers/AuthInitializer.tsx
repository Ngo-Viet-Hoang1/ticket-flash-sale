"use client";

import { useEffect } from 'react';
import { initAuthInterceptors } from './initAuthInterceptors';

export function AuthInitializer({ children }: { children: React.ReactNode }) {
  useEffect(() => {
    initAuthInterceptors();
  }, []);

  return <>{children}</>;
}
