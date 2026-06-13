"use client";

import Image from "next/image";
import { ArrowUpRight, Compass } from "lucide-react";

import { cn } from "@/lib/utils";

type PopularDestination = {
  name: string;
  tags: string[];
  imageAlt: string;
  imagePath: string;
  objectPosition?: string;
};

const destinations: PopularDestination[] = [
  {
    name: "Tokyo",
    tags: ["Food", "Culture"],
    imageAlt: "Tokyo skyline and landmark view.",
    imagePath: "/images/tokyo.png",
    objectPosition: "center center",
  },
  {
    name: "Paris",
    tags: ["Culture", "Leisure"],
    imageAlt: "Paris landmark view.",
    imagePath: "/images/paris.png",
    objectPosition: "center center",
  },
  {
    name: "Queenstown",
    tags: ["Nature", "Scenic"],
    imageAlt: "Queenstown mountains and lake scenery.",
    imagePath: "/images/queenstown.png",
    objectPosition: "center center",
  },
  {
    name: "Sydney",
    tags: ["Coastal", "Leisure"],
    imageAlt: "Sydney harbour landmark view.",
    imagePath: "/images/sydney.png",
    objectPosition: "center center",
  },
];

export default function PopularDestinations({
  activeDestination,
  onSelect,
}: {
  activeDestination?: string | null;
  onSelect: (destination: string) => void;
}) {
  return (
    <section className="space-y-5 sm:space-y-6">
      <div className="space-y-2">
        <p className="triply-kicker">Popular destinations</p>
        <h1 className="font-display text-[2.55rem] leading-[0.96] text-foreground sm:text-[3.35rem] lg:text-[4rem]">
          Choose a place and start shaping the trip.
        </h1>
        <p className="max-w-xl text-sm leading-7 text-muted-foreground sm:text-base">
          Tap a destination to drop it into the planner.
        </p>
      </div>

      <div className="-mx-4 flex gap-4 overflow-x-auto px-4 pb-2 md:mx-0 md:grid md:grid-cols-2 md:overflow-visible md:px-0 xl:grid-cols-4">
        {destinations.map((destination) => {
          const isActive = activeDestination?.trim().toLowerCase() === destination.name.toLowerCase();

          return (
            <article
              key={destination.name}
              role="button"
              tabIndex={0}
              onClick={() => onSelect(destination.name)}
              onKeyDown={(event) => {
                if (event.key === "Enter" || event.key === " ") {
                  event.preventDefault();
                  onSelect(destination.name);
                }
              }}
              className={cn(
                "group triply-panel relative w-[82vw] max-w-[360px] shrink-0 overflow-hidden p-0 text-left transition duration-200 hover:-translate-y-1 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring/60 focus-visible:ring-offset-2 focus-visible:ring-offset-background md:w-auto md:max-w-none",
                isActive ? "border-primary/45 shadow-[0_22px_50px_rgba(170,87,52,0.16)]" : "",
              )}
            >
              <div className="relative min-h-[368px]">
                <Image
                  src={destination.imagePath}
                  alt={destination.imageAlt}
                  fill
                  sizes="(max-width: 767px) 82vw, (max-width: 1279px) 50vw, 25vw"
                  className="object-cover transition duration-500 group-hover:scale-[1.03]"
                  style={{ objectPosition: destination.objectPosition }}
                />
                <div className="absolute inset-0 bg-gradient-to-t from-[rgba(17,21,28,0.72)] via-[rgba(17,21,28,0.22)] to-transparent" />

                <div className="absolute inset-x-0 top-0 flex items-start justify-between gap-3 p-4 sm:p-5">
                  <div className="flex flex-wrap gap-2">
                    {destination.tags.map((tag) => (
                      <span
                        key={tag}
                        className="rounded-full border border-white/25 bg-[rgba(255,255,255,0.18)] px-3 py-1 text-[11px] font-semibold uppercase tracking-[0.14em] text-white/95 backdrop-blur-sm"
                      >
                        {tag}
                      </span>
                    ))}
                  </div>

                  {isActive ? (
                    <span className="inline-flex items-center gap-1 rounded-full border border-white/28 bg-[rgba(255,255,255,0.18)] px-3 py-1 text-xs font-medium text-white backdrop-blur-sm">
                      <Compass className="h-3.5 w-3.5" />
                      Selected
                    </span>
                  ) : null}
                </div>

                <div className="absolute inset-x-0 bottom-0 p-5 sm:p-6">
                  <div className="flex items-end justify-between gap-4">
                    <h2 className="font-display text-[2.05rem] leading-none text-white sm:text-[2.2rem]">
                      {destination.name}
                    </h2>

                    <div className="inline-flex shrink-0 items-center gap-2 rounded-full border border-white/24 bg-[rgba(255,255,255,0.16)] px-4 py-2 text-sm font-medium text-white backdrop-blur-sm transition group-hover:bg-[rgba(255,255,255,0.22)]">
                      {isActive ? "Use again" : "Plan trip"}
                      <ArrowUpRight className="h-4 w-4" />
                    </div>
                  </div>
                </div>
              </div>
            </article>
          );
        })}
      </div>
    </section>
  );
}
