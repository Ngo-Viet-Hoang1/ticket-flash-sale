import Link from "next/link";
import { Header } from "@/components/Header";

export default function StorefrontLayout({
  children,
}: Readonly<{
  children: React.ReactNode;
}>) {
  return (
    <div className="flex min-h-screen flex-col">
      <Header />
      <main className="flex-1">{children}</main>
      <footer className="border-t border-border/70 bg-card/40 py-5 text-xs text-muted-foreground">
        <div className="mx-auto flex max-w-7xl flex-col gap-3 px-4 sm:px-6 md:flex-row md:items-center md:justify-between lg:px-8">
          <div className="flex flex-wrap items-center gap-x-2 gap-y-1">
            <span className="font-bold text-foreground">
              Chaotic Star Sea Stadium
            </span>
            <span aria-hidden="true" className="text-border">·</span>
            <span>1 Celestial Boulevard, Star Sea Metropolis</span>
          </div>

          <div className="flex flex-wrap items-center gap-x-4 gap-y-1.5">
            <nav aria-label="Footer navigation" className="flex items-center gap-4">
              <Link href="/" className="transition-colors hover:text-foreground">
                Events
              </Link>
              <Link href="/directions" className="transition-colors hover:text-foreground">
                Directions
              </Link>
              <Link href="/#faq" className="transition-colors hover:text-foreground">
                FAQ
              </Link>
            </nav>
            <span aria-hidden="true" className="hidden text-border sm:inline">|</span>
            <span>USD · Gates open 2h before start</span>
          </div>
        </div>
      </footer>
    </div>
  );
}
