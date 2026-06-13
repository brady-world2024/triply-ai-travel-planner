"use client";

import Link from "next/link";
import { useEffect, useMemo, useState } from "react";
import { ArrowUpRight, CalendarRange, Share2, Sparkles } from "lucide-react";
import { toast } from "sonner";

import { listTrips } from "@/app/lib/api";
import { getErrorMessage, isUnauthorizedError } from "@/app/lib/errors";
import type { TripListItem } from "@/app/lib/tripSchema";

import { Button } from "@/components/ui/button";

function fmtDate(s: string) {
  return s ? new Date(s).toLocaleDateString() : "";
}

function LoadingCard() {
  return <div className="h-56 animate-pulse rounded-[28px] bg-white/65 shadow-[0_14px_36px_rgba(35,33,28,0.05)]" />;
}

export default function TripsPage() {
  const [items, setItems] = useState<TripListItem[]>([]);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    (async () => {
      try {
        const data = await listTrips(20);
        setItems(data);
      } catch (e: unknown) {
        if (isUnauthorizedError(e)) return;
        const msg = getErrorMessage(e, "Failed to load trips");
        toast.error("Load failed", { description: msg });
      } finally {
        setLoading(false);
      }
    })();
  }, []);

  const totalTrips = items.length;
  const latestTrip = useMemo(() => items[0] ?? null, [items]);

  return (
    <div className="relative overflow-hidden pb-10 pt-6 sm:pb-14 sm:pt-8">
      <div className="pointer-events-none absolute inset-x-0 top-0 h-[360px] bg-[radial-gradient(circle_at_top_left,rgba(243,191,137,0.16),transparent_32%),radial-gradient(circle_at_top_right,rgba(115,152,170,0.12),transparent_34%)]" />
      <div className="triply-shell relative space-y-6 sm:space-y-8">
        <section className="triply-panel px-6 py-6 sm:px-8 sm:py-8">
          <div className="flex flex-col gap-5 lg:flex-row lg:items-end lg:justify-between">
            <div className="space-y-3">
              <p className="triply-kicker">Your travel library</p>
              <h1 className="font-display text-4xl text-foreground sm:text-5xl">
                Saved itineraries, ready to revisit.
              </h1>
              <p className="max-w-2xl text-sm leading-7 text-muted-foreground sm:text-base">
                Every generated trip lives here with its travel window, creation date, and share readiness.
              </p>
            </div>

            <div className="flex flex-col gap-3 sm:flex-row sm:items-center lg:justify-end">
              <div className="inline-flex h-12 items-center gap-3 rounded-full border border-border/70 bg-white/78 px-4 text-sm text-muted-foreground shadow-[0_12px_28px_rgba(35,33,28,0.05)]">
                <span className="triply-kicker text-muted-foreground">Collection</span>
                <span className="font-display text-2xl leading-none text-foreground">{totalTrips}</span>
                <span>saved itineraries</span>
              </div>
              <Button asChild size="lg" className="w-full sm:w-auto">
                <Link href="/">Create a new trip</Link>
              </Button>
            </div>
          </div>
        </section>

        {loading ? (
          <div className="grid gap-4 md:grid-cols-2 xl:grid-cols-3">
            <LoadingCard />
            <LoadingCard />
            <LoadingCard />
          </div>
        ) : items.length === 0 ? (
          <section className="triply-panel px-6 py-10 text-center sm:px-8">
            <div className="mx-auto inline-flex h-12 w-12 items-center justify-center rounded-2xl bg-primary/10 text-primary">
              <Sparkles className="h-5 w-5" />
            </div>
            <h2 className="mt-4 font-display text-3xl text-foreground">No trips yet</h2>
            <p className="mx-auto mt-3 max-w-xl text-sm leading-7 text-muted-foreground sm:text-base">
              Start with a destination and travel style, then Triply will save the generated itinerary here for future viewing and sharing.
            </p>
            <Button asChild className="mt-6">
              <Link href="/">Plan your first trip</Link>
            </Button>
          </section>
        ) : (
          <>
            {latestTrip ? (
              <section className="triply-panel px-6 py-6 sm:px-8 sm:py-7">
                <div className="flex flex-col gap-4 lg:flex-row lg:items-end lg:justify-between">
                  <div>
                    <p className="triply-kicker">Most recent itinerary</p>
                    <h2 className="mt-2 font-display text-3xl text-foreground sm:text-4xl">
                      {latestTrip.destination}
                    </h2>
                    <p className="mt-3 flex flex-wrap items-center gap-3 text-sm text-muted-foreground">
                      <span className="inline-flex items-center gap-2">
                        <CalendarRange className="h-4 w-4 text-primary" />
                        {latestTrip.departDate ?? "TBD"} - {latestTrip.returnDate ?? "TBD"}
                      </span>
                      <span>Created {fmtDate(latestTrip.createdAt)}</span>
                    </p>
                  </div>
                  <Button asChild variant="outline" className="sm:self-start lg:self-auto">
                    <Link href={`/trip/${latestTrip.id}`}>
                      Open latest trip
                      <ArrowUpRight className="h-4 w-4" />
                    </Link>
                  </Button>
                </div>
              </section>
            ) : null}

            <div className="grid gap-4 md:grid-cols-2 xl:grid-cols-3">
              {items.map((trip) => (
                <Link
                  key={trip.id}
                  href={`/trip/${trip.id}`}
                  className="group triply-panel flex h-full min-h-[264px] flex-col justify-between overflow-hidden px-5 py-5 transition-transform duration-200 hover:-translate-y-1 sm:px-6 sm:py-6"
                >
                  <div className="space-y-5">
                    <div className="flex flex-wrap items-center justify-between gap-2 text-xs text-muted-foreground">
                      <span className="rounded-full border border-border/70 bg-white/74 px-3 py-1">
                        Created {fmtDate(trip.createdAt)}
                      </span>
                      {trip.shareUrl ? (
                        <span className="inline-flex items-center gap-1 rounded-full border border-primary/15 bg-primary/10 px-3 py-1 text-primary">
                          <Share2 className="h-3.5 w-3.5" />
                          Share ready
                        </span>
                      ) : null}
                    </div>

                    <div className="space-y-2">
                      <p className="triply-kicker">Destination</p>
                      <h3 className="mt-2 font-display text-3xl text-foreground">
                        {trip.destination}
                      </h3>
                      <p className="text-sm leading-6 text-muted-foreground">
                        Reopen the itinerary, review the day-by-day route, or copy the public link if one is ready.
                      </p>
                    </div>

                    <div className="rounded-[22px] border border-border/70 bg-white/78 px-4 py-4 text-sm leading-6 text-muted-foreground">
                      <span className="font-medium text-foreground">Travel window</span>
                      <div className="mt-1">
                        {trip.departDate ?? "TBD"} - {trip.returnDate ?? "TBD"}
                      </div>
                    </div>
                  </div>

                  <div className="mt-6 flex items-center justify-between text-sm font-medium text-foreground">
                    <span>View itinerary</span>
                    <ArrowUpRight className="h-4 w-4 transition-transform duration-200 group-hover:translate-x-0.5 group-hover:-translate-y-0.5" />
                  </div>
                </Link>
              ))}
            </div>
          </>
        )}
      </div>
    </div>
  );
}
