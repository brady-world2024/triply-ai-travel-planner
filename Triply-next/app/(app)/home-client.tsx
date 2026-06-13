"use client";

import { useState } from "react";

import PopularDestinations from "@/app/components/PopularDestinations";
import TripForm from "@/app/components/TripForm";
import type { TripFormPrefillRequest } from "@/app/components/TripForm";

export default function HomeClient() {
  const [prefillRequest, setPrefillRequest] = useState<TripFormPrefillRequest | null>(null);

  const onPrefillDestination = (destination: string) => {
    setPrefillRequest({
      destination,
      requestId: Date.now(),
    });
  };

  return (
    <section className="relative overflow-hidden pb-10 pt-6 sm:pb-14 sm:pt-8 lg:pb-16 lg:pt-10">
      <div className="pointer-events-none absolute inset-x-0 top-0 h-[420px] bg-[radial-gradient(circle_at_top_left,rgba(242,178,102,0.15),transparent_32%),radial-gradient(circle_at_top_right,rgba(83,129,143,0.1),transparent_34%)]" />
      <div className="triply-shell relative space-y-8 sm:space-y-10">
        <PopularDestinations
          activeDestination={prefillRequest?.destination ?? null}
          onSelect={onPrefillDestination}
        />

        <section className="triply-panel relative overflow-hidden px-4 py-4 sm:px-6 sm:py-6 lg:px-7">
          <div className="pointer-events-none absolute inset-x-0 top-0 h-20 bg-gradient-to-r from-primary/10 via-transparent to-amber-200/12" />
          <div className="relative">
            <TripForm prefillRequest={prefillRequest} />
          </div>
        </section>
      </div>
    </section>
  );
}
