"use client";

import { useEffect, useState } from "react";
import { useParams } from "next/navigation";
import { Compass } from "lucide-react";

import { getOwnerTrip } from "@/app/lib/api";
import type { OwnerTripDetailResponse } from "@/app/lib/tripSchema";
import {
  getErrorMessage,
  getErrorStatus,
  isUnauthorizedError,
} from "@/app/lib/errors";
import TripDetailView from "@/app/components/TripDetailView";

function LoadingState() {
  return (
    <div className="triply-shell py-8 sm:py-10">
      <div className="triply-panel px-6 py-8 sm:px-8">
        <div className="animate-pulse space-y-5">
          <div className="h-5 w-32 rounded-full bg-muted" />
          <div className="h-12 w-3/5 rounded-full bg-muted/80" />
          <div className="h-5 w-1/2 rounded-full bg-muted/70" />
          <div className="grid gap-4 md:grid-cols-3">
            <div className="h-28 rounded-[24px] bg-muted/70" />
            <div className="h-28 rounded-[24px] bg-muted/70" />
            <div className="h-28 rounded-[24px] bg-muted/70" />
          </div>
        </div>
      </div>
    </div>
  );
}

function ErrorState({ message }: { message: string }) {
  return (
    <div className="triply-shell py-8 sm:py-10">
      <div className="triply-panel px-6 py-8 text-center sm:px-8">
        <div className="mx-auto inline-flex h-12 w-12 items-center justify-center rounded-2xl bg-destructive/10 text-destructive">
          <Compass className="h-5 w-5" />
        </div>
        <h1 className="mt-4 font-display text-3xl text-foreground">Unable to load this itinerary</h1>
        <p className="mx-auto mt-3 max-w-xl text-sm leading-7 text-muted-foreground sm:text-base">
          {message}
        </p>
      </div>
    </div>
  );
}

export default function TripDetailPage() {
  const params = useParams<{ id: string }>();
  const tripId = params?.id;

  const [trip, setTrip] = useState<OwnerTripDetailResponse | null>(null);
  const [error, setError] = useState("");

  useEffect(() => {
    if (!tripId) return;

    let cancelled = false;

    (async () => {
      try {
        const data = await getOwnerTrip(tripId);
        if (cancelled) return;
        setTrip(data);
      } catch (e: unknown) {
        if (cancelled || isUnauthorizedError(e)) return;

        const status = getErrorStatus(e);
        if (status === 404) {
          setError("Trip not found.");
          return;
        }

        setError(getErrorMessage(e, "Failed to load trip"));
      }
    })();

    return () => {
      cancelled = true;
    };
  }, [tripId]);

  if (!tripId) return <LoadingState />;
  if (error) return <ErrorState message={error} />;
  if (!trip) return <LoadingState />;

  return (
    <TripDetailView
      heading="Owner itinerary"
      trip={trip}
      shareUrl={trip.shareUrl}
      readOnlyNote={trip.shareUrl ? undefined : "A public share link is not available for this itinerary yet."}
      variant="owner"
    />
  );
}
