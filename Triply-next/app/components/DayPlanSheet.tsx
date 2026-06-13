"use client";

import { Sparkles } from "lucide-react";

import { DayPlan } from "@/app/lib/tripSchema";
import RouteMap from "@/app/components/RouteMap";
import { Badge } from "@/components/ui/badge";

export default function DayPlanSheet({
  dayPlan,
  destination,
  showAdvice,
  advice,
}: {
  dayPlan: DayPlan;
  destination: string;
  showAdvice: boolean;
  advice: string;
}) {
  return (
    <section className="a4-page" data-testid="day-plan">
      <article className="triply-panel print-flat overflow-hidden px-5 py-5 sm:px-6 sm:py-6">
        <div className="flex flex-col gap-4 border-b border-border/70 pb-5 sm:flex-row sm:items-start sm:justify-between">
          <div className="flex items-start gap-4">
            <div className="inline-flex h-14 w-14 shrink-0 flex-col items-center justify-center rounded-[22px] bg-primary text-primary-foreground shadow-[0_14px_30px_rgba(170,87,52,0.2)]">
              <span className="text-[11px] uppercase tracking-[0.18em] opacity-80">Day</span>
              <span className="font-display text-2xl leading-none">{dayPlan.day}</span>
            </div>

            <div className="space-y-2">
              <div className="flex flex-wrap items-center gap-2">
                <Badge variant="outline" className="bg-white/75 text-muted-foreground">
                  {dayPlan.date}
                </Badge>
                <Badge variant="secondary" className="bg-primary/10 text-primary hover:bg-primary/10">
                  {destination}
                </Badge>
              </div>
              {dayPlan.summary ? (
                <p className="max-w-3xl text-sm leading-7 text-muted-foreground sm:text-base">
                  {dayPlan.summary}
                </p>
              ) : (
                <p className="text-sm leading-7 text-muted-foreground sm:text-base">
                  A structured route for this day is ready below.
                </p>
              )}
            </div>
          </div>
        </div>

        <div className="space-y-5 pt-5">
          <RouteMap items={dayPlan.schedule} destination={destination} />

          {showAdvice ? (
            <div className="rounded-[24px] border border-primary/15 bg-primary/[0.05] px-5 py-5">
              <div className="flex items-center gap-2 text-sm font-semibold text-foreground">
                <Sparkles className="h-4 w-4 text-primary" />
                Trip advice
              </div>
              <p className="mt-3 text-sm leading-7 text-muted-foreground">
                {advice}
              </p>
            </div>
          ) : null}
        </div>
      </article>
    </section>
  );
}
