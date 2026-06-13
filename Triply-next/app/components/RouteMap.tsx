"use client";

import { useState } from "react";
import { Image as ImageIcon, MoveRight } from "lucide-react";

import { ScheduleItem } from "@/app/lib/tripSchema";
import { iconByCategory, iconByTransportMode } from "@/app/components/icons";
import { Badge } from "@/components/ui/badge";
import PoiImageModal from "@/app/components/PoiImageModal";

function formatDuration(min: number) {
  if (!min) return "";
  if (min < 60) return `${min}m`;
  const h = Math.floor(min / 60);
  const m = min % 60;
  return m ? `${h}h ${m}m` : `${h}h`;
}

export default function RouteMap({
  items,
  destination,
}: {
  items: ScheduleItem[];
  destination: string;
}) {
  const [selectedItem, setSelectedItem] = useState<ScheduleItem | null>(null);

  return (
    <>
      <div className="rounded-[24px] border border-border/70 bg-background/82 p-4 sm:p-5">
        <div className="flex flex-col gap-2 border-b border-border/70 pb-4 sm:flex-row sm:items-end sm:justify-between">
          <div>
            <p className="triply-kicker">Daily route</p>
            <h3 className="mt-2 text-lg font-semibold text-foreground">Move through the day with clarity</h3>
          </div>
          <p className="text-sm text-muted-foreground">{items.length} planned stops</p>
        </div>

        <div className="mt-5 space-y-4">
          {items.map((ev, idx) => {
            const CatIcon = iconByCategory(ev.category);
            const TIcon = iconByTransportMode(ev.transportMode);
            const poiName = ev.place?.name || ev.title;

            return (
              <div
                key={`${ev.time}-${idx}`}
                className="grid grid-cols-[88px_16px_minmax(0,1fr)] gap-3 sm:grid-cols-[96px_20px_minmax(0,1fr)] sm:gap-4"
                data-testid="schedule-item"
              >
                <div className="pt-2">
                  <div className="inline-flex rounded-full border border-border/70 bg-background/90 px-3 py-1.5 text-sm font-semibold tabular-nums text-foreground shadow-[0_8px_18px_rgba(35,33,28,0.05)]">
                    {ev.time}
                  </div>
                </div>

                <div className="flex flex-col items-center pt-3">
                  <div className="inline-flex h-3 w-3 rounded-full bg-primary shadow-[0_0_0_6px_rgba(170,87,52,0.12)]" />
                  {idx !== items.length - 1 ? (
                    <div className="mt-2 h-full w-px bg-gradient-to-b from-primary/45 via-border to-transparent" />
                  ) : null}
                </div>

                <div className="rounded-[24px] border border-border/70 bg-white/86 p-4 shadow-[0_12px_28px_rgba(35,33,28,0.05)]">
                  <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
                    <div className="min-w-0 space-y-2">
                      <div className="flex flex-wrap items-center gap-2">
                        <span className="inline-flex h-9 w-9 items-center justify-center rounded-2xl bg-primary/10 text-primary">
                          <CatIcon className="h-4 w-4" />
                        </span>
                        <div>
                          <p className="text-base font-semibold text-foreground">{ev.title}</p>
                          <p className="text-sm text-muted-foreground">
                            {ev.place?.area ? `${ev.place.area} · ` : ""}
                            {destination}
                          </p>
                        </div>
                      </div>

                      <button
                        type="button"
                        className="group inline-flex max-w-full items-center gap-2 rounded-full border border-primary/15 bg-primary/[0.08] px-3 py-1.5 text-left text-sm font-medium text-primary transition hover:border-primary/30 hover:bg-primary/[0.12] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40"
                        onClick={() => setSelectedItem(ev)}
                        aria-label={`Preview images for ${poiName}`}
                      >
                        <span className="min-w-0 truncate">{poiName}</span>
                        <ImageIcon className="h-4 w-4 opacity-75 transition group-hover:opacity-100" />
                      </button>
                    </div>

                    <div className="flex shrink-0 flex-wrap items-center gap-2">
                      {formatDuration(ev.durationMinutes) ? (
                        <Badge variant="outline" className="bg-white/80 text-foreground">
                          {formatDuration(ev.durationMinutes)}
                        </Badge>
                      ) : null}
                      <span className="inline-flex h-9 w-9 items-center justify-center rounded-2xl border border-border/70 bg-background/80 text-muted-foreground">
                        <TIcon className="h-4 w-4" />
                      </span>
                    </div>
                  </div>

                  {ev.transfer ? (
                    <div className="mt-4 rounded-[20px] border border-border/60 bg-muted/35 px-4 py-3 text-sm leading-6 text-muted-foreground">
                      <span className="mr-2 inline-flex items-center gap-1 font-medium text-foreground/80">
                        <MoveRight className="h-3.5 w-3.5 text-primary" />
                        Route note
                      </span>
                      {ev.transfer}
                    </div>
                  ) : null}
                </div>
              </div>
            );
          })}
        </div>
      </div>

      <PoiImageModal
        destination={destination}
        name={selectedItem?.place?.name ?? selectedItem?.title ?? ""}
        canonicalName={selectedItem?.place?.canonicalName ?? null}
        placeType={selectedItem?.place?.placeType ?? null}
        category={selectedItem?.category ?? "other"}
        isOpen={selectedItem !== null}
        onClose={() => setSelectedItem(null)}
      />
    </>
  );
}
