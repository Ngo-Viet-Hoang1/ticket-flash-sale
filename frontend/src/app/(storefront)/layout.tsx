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
      <footer className="border-t border-border bg-card py-10 text-xs text-muted-foreground">
        <div className="mx-auto max-w-7xl px-4 sm:px-6 lg:px-8">
          <div className="grid grid-cols-1 gap-8 md:grid-cols-3">
            <div className="space-y-2">
              <p className="text-sm font-extrabold tracking-wide text-foreground">
                CHAOTIC STAR SEA STADIUM
              </p>
              <p className="leading-relaxed">
                1 Celestial Boulevard, Star Sea Metropolis
              </p>
            </div>

            <div className="space-y-2">
              <p className="font-bold uppercase tracking-wider text-foreground">
                Quick Links
              </p>
              <div className="flex flex-wrap gap-x-5 gap-y-2">
                <Link href="/" className="transition-colors hover:text-foreground">
                  Events
                </Link>
                <Link href="/#faq" className="transition-colors hover:text-foreground">
                  FAQ
                </Link>
              </div>
            </div>

            <div className="space-y-2 md:text-right">
              <p className="font-bold uppercase tracking-wider text-foreground">
                Box Office
              </p>
              <p>Prices displayed in USD • Gates open 2 hours prior to event start</p>
            </div>
          </div>
        </div>
      </footer>
    </div>
  );
}
