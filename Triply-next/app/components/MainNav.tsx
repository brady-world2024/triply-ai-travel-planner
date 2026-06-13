"use client";

import Link from "next/link";
import Image from "next/image";
import { useCallback, useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { Compass, History, LogOut, Plus, UserRound } from "lucide-react";
import { toast } from "sonner";

import { Button } from "@/components/ui/button";
import { hasSessionHint } from "@/app/lib/authClient";
import { getMeOptional, logout } from "@/app/lib/authApi";
import { getErrorMessage } from "@/app/lib/errors";

function getDisplayName(email: string): string {
  const localPart = email.split("@")[0]?.trim() ?? "";
  if (!localPart) return "traveler";
  return localPart.length > 24 ? `${localPart.slice(0, 24)}...` : localPart;
}

const AUTH_STORAGE_KEYS = new Set(["triply_token", "triply_session"]);

export default function MainNav() {
  const router = useRouter();

  const [authed, setAuthed] = useState(false);
  const [displayName, setDisplayName] = useState("");

  const loadAuthState = useCallback(async (force = false) => {
    const hinted = hasSessionHint();
    if (!hinted) {
      return { authed: false, displayName: "" };
    }

    const me = await getMeOptional({ force });
    if (!me) {
      return { authed: false, displayName: "" };
    }

    return { authed: true, displayName: getDisplayName(me.email) };
  }, []);

  useEffect(() => {
    let cancelled = false;

    const sync = async (force = false) => {
      const next = await loadAuthState(force);
      if (cancelled) return;
      setAuthed(next.authed);
      setDisplayName(next.displayName);
    };

    const onAuthChanged = () => {
      void sync(true);
    };

    const onStorage = (event: StorageEvent) => {
      if (event.storageArea && event.storageArea !== window.localStorage) return;
      if (event.key && !AUTH_STORAGE_KEYS.has(event.key)) return;
      void sync(true);
    };

    void sync(false);
    window.addEventListener("triply:auth", onAuthChanged);
    window.addEventListener("storage", onStorage);

    return () => {
      cancelled = true;
      window.removeEventListener("triply:auth", onAuthChanged);
      window.removeEventListener("storage", onStorage);
    };
  }, [loadAuthState]);

  const onLogout = async () => {
    try {
      await logout();
      setAuthed(false);
      setDisplayName("");
      router.replace("/login");
    } catch (e: unknown) {
      toast.error("Logout failed", {
        description: getErrorMessage(e, "Please try again."),
      });
    }
  };

  return (
    <header className="sticky top-0 z-50 px-3 py-3 sm:px-4">
      <div className="mx-auto w-full max-w-6xl">
        <div className="rounded-[30px] border border-white/75 bg-background/82 px-4 py-3 shadow-[0_18px_40px_rgba(35,33,28,0.08)] backdrop-blur-md sm:px-5">
          <div className="flex flex-col gap-3 lg:flex-row lg:items-center lg:justify-between">
            <Link href="/" className="flex min-w-0 items-center gap-3">
              <div className="overflow-hidden rounded-2xl border border-white/80 bg-white/80 shadow-[0_10px_24px_rgba(35,33,28,0.08)]">
                <Image
                  src="/images/logo.png"
                  alt="Triply"
                  width={92}
                  height={46}
                  className="h-11 w-[92px] object-cover"
                  priority
                />
              </div>

              <div className="min-w-0">
                <p className="triply-kicker">Triply</p>
                <p className="truncate text-sm font-semibold text-foreground sm:text-base">
                  AI travel plans with share-ready polish
                </p>
              </div>
            </Link>

            <div className="flex flex-col gap-3 xl:flex-row xl:items-center xl:justify-end">
              <nav className="flex flex-wrap items-center gap-2">
                <Button asChild variant="ghost" className="h-10 bg-white/50 px-4 text-foreground hover:bg-white">
                  <Link href="/">
                    <Plus className="h-4 w-4" />
                    New trip
                  </Link>
                </Button>

                {authed ? (
                  <Button asChild variant="ghost" className="h-10 bg-white/50 px-4 text-foreground hover:bg-white">
                    <Link href="/trips">
                      <History className="h-4 w-4" />
                      History
                    </Link>
                  </Button>
                ) : null}
              </nav>

              <div className="flex flex-wrap items-center gap-2 xl:justify-end">
                {authed ? (
                  <div className="inline-flex h-10 max-w-full items-center gap-2 rounded-full border border-white/80 bg-white/72 px-4 text-sm text-muted-foreground shadow-[0_10px_24px_rgba(35,33,28,0.05)]">
                    <UserRound className="h-4 w-4 text-primary" />
                    <span className="truncate">
                      Welcome, <span className="font-semibold text-foreground">{displayName}</span>
                    </span>
                  </div>
                ) : (
                  <div className="inline-flex min-h-10 items-center gap-2 rounded-full border border-white/80 bg-white/72 px-4 py-2 text-sm text-muted-foreground shadow-[0_10px_24px_rgba(35,33,28,0.05)]">
                    <Compass className="h-4 w-4 text-primary" />
                    Plan first, sign in when you are ready to create.
                  </div>
                )}

                {authed ? (
                  <Button variant="secondary" className="h-10 px-4" onClick={onLogout}>
                    <LogOut className="h-4 w-4" />
                    Logout
                  </Button>
                ) : (
                  <Button asChild className="h-10 px-5">
                    <Link href="/login">Login</Link>
                  </Button>
                )}
              </div>
            </div>
          </div>
        </div>
      </div>
    </header>
  );
}
