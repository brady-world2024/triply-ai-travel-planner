"use client";

import {
  CalendarRange,
  MapPinned,
  Route,
  Share2,
  Sparkles,
} from "lucide-react";

import DayPlanSheet from "@/app/components/DayPlanSheet";
import ShareBar from "@/app/components/ShareBar";
import type { TripData } from "@/app/lib/tripSchema";
import { Badge } from "@/components/ui/badge";

function formatDateRange(startDate: string | null, endDate: string | null): string {
  if (startDate && endDate) return `${startDate} - ${endDate}`;
  return startDate ?? endDate ?? "Dates to be confirmed";
}

function buildHeroCopy(trip: TripData): string {
  const firstSummary = trip.itinerary.find((day) => day.summary)?.summary?.trim();
  const source = firstSummary || trip.advice.trim();
  if (!source) return "A structured itinerary is ready, grouped day by day for easier planning.";
  return source.length > 190 ? `${source.slice(0, 187)}...` : source;
}

export default function TripDetailView({
  heading,
  trip,
  shareUrl,
  readOnlyNote,
  variant = "owner",
}: {
  heading: string;
  trip: TripData;
  shareUrl?: string | null;
  readOnlyNote?: string;
  variant?: "owner" | "shared";
}) {
  const dateRange = formatDateRange(trip.departDate, trip.returnDate);
  const totalDays = trip.itinerary.length;
  const totalStops = trip.itinerary.reduce(
    (count, dayPlan) => count + dayPlan.schedule.length,
    0,
  );
  const heroCopy = buildHeroCopy(trip);
  const accessLabel = variant === "shared" ? "Read-only public trip" : "Saved owner itinerary";

  return (
    <div
      className="relative overflow-hidden pb-10 pt-6 sm:pb-14 sm:pt-8"
      data-testid="trip-detail-view"
    >
      <div className="pointer-events-none absolute inset-x-0 top-0 h-[520px] bg-[radial-gradient(circle_at_top_left,rgba(243,191,137,0.16),transparent_32%),radial-gradient(circle_at_top_right,rgba(115,152,170,0.14),transparent_34%)]" />
      <div className="triply-shell relative space-y-6 sm:space-y-8">
        <section className="triply-panel relative overflow-hidden px-6 py-6 sm:px-8 sm:py-8">
          <div className="pointer-events-none absolute inset-x-0 top-0 h-24 bg-gradient-to-r from-primary/12 via-transparent to-sky-200/20" />
          <div className="relative grid gap-6 lg:grid-cols-[minmax(0,1fr)_292px] lg:items-start">
            <div className="space-y-5">
              <div className="flex flex-wrap items-center gap-2">
                <Badge variant="secondary" className="bg-primary/10 text-primary hover:bg-primary/10">
                  {heading}
                </Badge>
                <Badge variant="outline" className="bg-white/75 text-muted-foreground">
                  {accessLabel}
                </Badge>
              </div>

              <div className="space-y-3">
                <p className="triply-kicker">Trip overview</p>
                <div className="space-y-2">
                  <h1
                    className="font-display text-4xl text-foreground sm:text-5xl lg:text-[3.8rem]"
                    data-testid="trip-destination"
                  >
                    {trip.destination}
                  </h1>
                  <p className="flex flex-wrap items-center gap-2 text-sm text-muted-foreground sm:text-base">
                    <CalendarRange className="h-4 w-4 text-primary" />
                    <span>{dateRange}</span>
                  </p>
                </div>
              </div>

              <p className="max-w-3xl text-base leading-7 text-muted-foreground sm:text-lg">
                {heroCopy}
              </p>

              {readOnlyNote ? (
                <div className="rounded-[22px] border border-border/70 bg-white/80 px-4 py-4 text-sm leading-6 text-muted-foreground shadow-[0_12px_28px_rgba(35,33,28,0.05)]">
                  {readOnlyNote}
                </div>
              ) : null}
            </div>

            <div className="grid gap-3 sm:grid-cols-3 lg:grid-cols-1">
              <div className="triply-subtle-panel h-full px-4 py-4">
                <div className="flex items-center gap-2 text-sm font-semibold text-foreground">
                  <CalendarRange className="h-4 w-4 text-primary" />
                  Days planned
                </div>
                <p className="mt-3 font-display text-3xl text-foreground" data-testid="trip-days-count">
                  {totalDays}
                </p>
                <p className="mt-1 text-sm text-muted-foreground">
                  Structured day blocks for easier scanning.
                </p>
              </div>

              <div className="triply-subtle-panel h-full px-4 py-4">
                <div className="flex items-center gap-2 text-sm font-semibold text-foreground">
                  <Route className="h-4 w-4 text-primary" />
                  Planned stops
                </div>
                <p className="mt-3 font-display text-3xl text-foreground" data-testid="trip-stops-count">
                  {totalStops}
                </p>
                <p className="mt-1 text-sm text-muted-foreground">
                  Balanced across your itinerary timeline.
                </p>
              </div>

              <div className="triply-subtle-panel h-full px-4 py-4">
                <div className="flex items-center gap-2 text-sm font-semibold text-foreground">
                  {shareUrl ? (
                    <Share2 className="h-4 w-4 text-primary" />
                  ) : (
                    <MapPinned className="h-4 w-4 text-primary" />
                  )}
                  {shareUrl ? "Share-ready" : "Trip mode"}
                </div>
                <p className="mt-3 text-base font-semibold text-foreground">
                  {shareUrl ? "Public link available" : accessLabel}
                </p>
                <p className="mt-1 text-sm text-muted-foreground">
                  {shareUrl
                    ? "Copy, email, print, or send the public itinerary link."
                    : "A calm, read-only presentation designed for visitors."}
                </p>
              </div>
            </div>
          </div>
        </section>

        <div className="grid gap-6 xl:grid-cols-[minmax(0,1fr)_320px] xl:items-start">
          <div className="space-y-6">
            {trip.itinerary.map((dayPlan, idx) => (
              <DayPlanSheet
                key={`${dayPlan.day}-${dayPlan.date}`}
                dayPlan={dayPlan}
                destination={trip.destination}
                showAdvice={idx === 0}
                advice={trip.advice}
              />
            ))}
          </div>

          <aside className="no-print xl:sticky xl:top-24">
            <div className="triply-panel space-y-5 px-5 py-5 sm:px-6">
              {shareUrl ? (
                <>
                  <ShareBar embedded shareUrl={shareUrl} title={trip.destination} />
                  <div className="triply-fade-divider h-px" />
                </>
              ) : null}

              <div className="flex items-center gap-2 text-sm font-semibold text-foreground">
                <Sparkles className="h-4 w-4 text-primary" />
                Planning note
              </div>
              <div className="rounded-[22px] border border-border/70 bg-white/78 px-4 py-4 text-sm leading-7 text-muted-foreground shadow-[0_12px_28px_rgba(35,33,28,0.05)]">
                {trip.advice}
              </div>
            </div>
          </aside>
        </div>
      </div>
    </div>
  );
}
