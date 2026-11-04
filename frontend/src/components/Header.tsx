"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { Suspense, useEffect, useState } from "react";
import { Calendar, Compass, LogOut, Menu, ReceiptText, Ticket, type LucideIcon } from "lucide-react";
import { useAuthStore } from "@/shared/stores/useAuthStore";
import { useLogoutMutation } from "@/features/auth";
import { cn } from "@/shared/lib/utils";
import { ThemeToggle } from "@/components/ThemeToggle";
import { Button } from "@/shared/ui/button";
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuLabel,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from "@/shared/ui/dropdown-menu";
import {
  Sheet,
  SheetContent,
  SheetHeader,
  SheetTitle,
  SheetTrigger,
} from "@/shared/ui/sheet";

interface NavItem {
  href: string;
  label: string;
  icon: LucideIcon;
  exact?: boolean;
}

const NAV_ITEMS: NavItem[] = [
  { href: "/", label: "Events", icon: Calendar, exact: true },
  { href: "/directions", label: "Directions", icon: Compass },
];

const TICKETS_NAV_ITEM: NavItem = { href: "/tickets", label: "My Tickets", icon: Ticket };

const USER_NAV_ITEMS: NavItem[] = [
  { href: "/orders", label: "My Orders", icon: ReceiptText },
  { href: "/tickets", label: "My Tickets", icon: Ticket },
];

function NavLinksList({
  pathname,
  mobile = false,
  isAuthed = false,
  onNavigate,
}: {
  pathname?: string | null;
  mobile?: boolean;
  isAuthed?: boolean;
  onNavigate?: () => void;
}) {
  const items = isAuthed && !mobile ? [...NAV_ITEMS, TICKETS_NAV_ITEM] : NAV_ITEMS;

  return (
    <>
      {items.map(({ href, label, icon: Icon, exact }) => {
        const isActive = Boolean(
          pathname && (exact ? pathname === href : pathname.startsWith(href)),
        );
        const linkStyle = mobile
          ? isActive
            ? "bg-accent text-accent-foreground font-semibold"
            : "text-foreground hover:bg-accent"
          : isActive
            ? "bg-white/15 text-white font-semibold"
            : "text-slate-200 hover:bg-white/10 hover:text-white";

        return (
          <Link
            key={href}
            href={href}
            onClick={onNavigate}
            className={cn(
              "flex items-center gap-2 rounded-md text-sm font-medium transition-colors",
              mobile ? "p-2.5" : "px-3 py-1.5",
              linkStyle,
            )}
          >
            <Icon className="h-4 w-4 shrink-0" />
            <span>{label}</span>
          </Link>
        );
      })}
    </>
  );
}

function ActiveNavLinks({
  mobile,
  isAuthed,
  onNavigate,
}: {
  mobile?: boolean;
  isAuthed?: boolean;
  onNavigate?: () => void;
}) {
  const pathname = usePathname();
  return (
    <NavLinksList pathname={pathname} mobile={mobile} isAuthed={isAuthed} onNavigate={onNavigate} />
  );
}

export function Header() {
  const router = useRouter();
  const { user } = useAuthStore();
  const [mobileOpen, setMobileOpen] = useState(false);
  const [hidden, setHidden] = useState(false);

  useEffect(() => {
    let lastY = window.scrollY;
    const onScroll = () => {
      const y = window.scrollY;
      if (Math.abs(y - lastY) > 12) {
        setHidden(y > lastY && y > 64);
        lastY = y;
      }
    };
    window.addEventListener("scroll", onScroll, { passive: true });
    return () => window.removeEventListener("scroll", onScroll);
  }, []);

  const logoutMutation = useLogoutMutation({
    onSuccess: () => router.push("/"),
    onError: () => router.push("/"),
  });

  const handleLogout = () => {
    setMobileOpen(false);
    logoutMutation.mutate();
  };

  return (
    <header
      className={cn(
        "sticky top-0 z-50 w-full border-b border-white/15 bg-blue-950/90 text-white backdrop-blur-md transition-transform duration-200 dark:border-border/80 dark:bg-background/85",
        hidden && "-translate-y-full",
      )}
    >
      <div className="mx-auto flex h-14 max-w-7xl items-center justify-between gap-2 px-4 sm:px-6 lg:px-8">
        <Link
          href="/"
          className="flex min-w-0 items-center gap-2.5 sm:gap-3 group"
        >
          <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-md bg-amber-400 text-slate-950 font-black text-sm tracking-wider">
            CSS
          </div>
          <div className="flex min-w-0 flex-col">
            <span className="truncate text-sm font-extrabold tracking-tight leading-none text-white group-hover:text-amber-400 transition-colors">
              CHAOTIC STAR SEA
            </span>
            <span className="truncate text-[11px] font-medium text-slate-300 tracking-wide mt-1">
              National Stadium
            </span>
          </div>
        </Link>

        <nav className="hidden md:flex items-center gap-1">
          <Suspense fallback={<NavLinksList />}>
            <ActiveNavLinks isAuthed={Boolean(user)} />
          </Suspense>
        </nav>

        <div className="flex shrink-0 items-center gap-2 sm:gap-2.5">
          <ThemeToggle className="border-white/20 text-slate-200 hover:bg-white/10 hover:text-white" />

          {user ? (
            <DropdownMenu>
              <DropdownMenuTrigger asChild>
                <Button
                  variant="outline"
                  size="sm"
                  className="gap-2 border-white/20 bg-white/10 text-white hover:bg-white/20 hover:text-white font-medium"
                >
                  <span className="flex h-6 w-6 items-center justify-center rounded-full bg-amber-400 text-slate-950 font-bold text-xs">
                    {user.email.charAt(0).toUpperCase()}
                  </span>
                  <span className="hidden sm:inline max-w-35 truncate text-xs font-semibold">
                    {user.email}
                  </span>
                </Button>
              </DropdownMenuTrigger>
              <DropdownMenuContent align="end" className="w-56">
                <DropdownMenuLabel>
                  <p className="text-xs font-medium text-foreground truncate">
                    {user.email}
                  </p>
                  <p className="text-[10px] text-muted-foreground mt-1 font-mono">
                    Role:{" "}
                    <span className="text-primary font-semibold">
                      {user.role}
                    </span>
                  </p>
                </DropdownMenuLabel>
                <DropdownMenuSeparator />
                {USER_NAV_ITEMS.map(({ href, label, icon: Icon }) => (
                  <DropdownMenuItem key={href} asChild>
                    <Link href={href} className="flex cursor-pointer items-center gap-2">
                      <Icon className="h-4 w-4" />
                      <span>{label}</span>
                    </Link>
                  </DropdownMenuItem>
                ))}
                <DropdownMenuSeparator />
                <DropdownMenuItem
                  onClick={handleLogout}
                  className="flex items-center gap-2 text-destructive focus:text-destructive cursor-pointer"
                >
                  <LogOut className="h-4 w-4" />
                  <span>Sign Out</span>
                </DropdownMenuItem>
              </DropdownMenuContent>
            </DropdownMenu>
          ) : (
            <div className="hidden sm:flex items-center gap-2">
              <Button
                asChild
                variant="ghost"
                size="sm"
                className="border border-white/40 text-slate-200 hover:bg-white/10 hover:text-white"
              >
                <Link href="/login">Sign In</Link>
              </Button>
              <Button
                asChild
                size="sm"
                className="bg-amber-400 hover:bg-amber-300 text-slate-950 font-bold"
              >
                <Link href="/register">Sign Up</Link>
              </Button>
            </div>
          )}

          <Sheet open={mobileOpen} onOpenChange={setMobileOpen}>
            <SheetTrigger asChild>
              <Button
                variant="outline"
                size="icon"
                className="md:hidden border-white/20 bg-transparent text-white hover:bg-white/10 hover:text-white"
                aria-label="Open navigation menu"
              >
                <Menu className="h-5 w-5" />
              </Button>
            </SheetTrigger>
            <SheetContent
              side="right"
              className="w-75 sm:w-90 p-6 flex flex-col justify-between"
            >
              <div className="space-y-6">
                <SheetHeader className="text-left">
                  <SheetTitle className="flex items-center gap-2.5 text-base font-extrabold">
                    <span className="flex h-8 w-8 items-center justify-center rounded-md bg-amber-400 text-slate-950 font-black text-xs">
                      CSS
                    </span>
                    <span>CHAOTIC STAR SEA</span>
                  </SheetTitle>
                </SheetHeader>

                <nav className="flex flex-col space-y-1">
                  <Suspense fallback={<NavLinksList mobile />}>
                    <ActiveNavLinks
                      mobile
                      onNavigate={() => setMobileOpen(false)}
                    />
                  </Suspense>
                </nav>
              </div>

              <div className="pt-6 border-t border-border">
                {user ? (
                  <div className="space-y-3">
                    <p className="text-xs text-muted-foreground truncate">
                      Signed in as{" "}
                      <span className="font-semibold text-foreground">
                        {user.email}
                      </span>
                    </p>
                    {USER_NAV_ITEMS.map(({ href, label, icon: Icon }) => (
                      <Link
                        key={href}
                        href={href}
                        onClick={() => setMobileOpen(false)}
                        className="flex items-center gap-2 rounded-md p-2.5 text-sm font-medium text-foreground transition-colors hover:bg-accent"
                      >
                        <Icon className="h-4 w-4 shrink-0" />
                        <span>{label}</span>
                      </Link>
                    ))}
                    <Button
                      variant="outline"
                      size="sm"
                      onClick={handleLogout}
                      className="w-full text-destructive hover:bg-destructive/10"
                    >
                      <LogOut className="h-4 w-4 mr-2" />
                      Sign Out
                    </Button>
                  </div>
                ) : (
                  <div className="grid grid-cols-2 gap-2">
                    <Button
                      asChild
                      variant="outline"
                      size="sm"
                      onClick={() => setMobileOpen(false)}
                    >
                      <Link href="/login">Sign In</Link>
                    </Button>
                    <Button
                      asChild
                      size="sm"
                      className="bg-amber-400 hover:bg-amber-300 text-slate-950 font-bold"
                      onClick={() => setMobileOpen(false)}
                    >
                      <Link href="/register">Sign Up</Link>
                    </Button>
                  </div>
                )}
              </div>
            </SheetContent>
          </Sheet>
        </div>
      </div>
    </header>
  );
}
