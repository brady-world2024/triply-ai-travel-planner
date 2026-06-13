"use client";

import { useEffect, useState } from "react";
import { useParams } from "next/navigation";
import { Link2Off } from "lucide-react";

import { getSharedTrip } from "@/app/lib/api";
import type { SharedTripDetailResponse } from "@/app/lib/tripSchema";
import { getErrorCode, getErrorMessage, getErrorStatus } from "@/app/lib/errors";
import TripDetailView from "@/app/components/TripDetailView";

function LoadingState() {
  return (
    <div className="triply-shell py-8 sm:py-10">
      <div className="triply-panel px-6 py-8 sm:px-8">
        <div className="animate-pulse space-y-5">
          <div className="h-5 w-36 rounded-full bg-muted" />
          <div className="h-12 w-3/4 rounded-full bg-muted/80" />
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
        <div className="mx-auto inline-flex h-12 w-12 items-center justify-center rounded-2xl bg-secondary text-foreground">
          <Link2Off className="h-5 w-5" />
        </div>
        <h1 className="mt-4 font-display text-3xl text-foreground">This shared trip is not available</h1>
        <p className="mx-auto mt-3 max-w-xl text-sm leading-7 text-muted-foreground sm:text-base">
          {message}
        </p>
      </div>
    </div>
  );
}

export default function SharedTripPage() {
  const params = useParams<{ token: string }>();
  const token = params?.token;

  const [trip, setTrip] = useState<SharedTripDetailResponse | null>(null);
  const [error, setError] = useState("");

  useEffect(() => {
    if (!token) return;

    let cancelled = false;

    (async () => {
      try {
        const data = await getSharedTrip(token);
        if (cancelled) return;
        setTrip(data);
      } catch (e: unknown) {
        if (cancelled) return;

        const status = getErrorStatus(e);
        const code = getErrorCode(e);

        if (status === 404 || code === "share_link_not_found") {
          setError("Share link not found.");
          return;
        }

        if (status === 410 || code === "share_link_expired") {
          setError("This share link has expired.");
          return;
        }

        if (status === 400 || code === "invalid_share_token") {
          setError("This share link is invalid.");
          return;
        }

        setError(getErrorMessage(e, "Failed to load shared itinerary"));
      }
    })();

    return () => {
      cancelled = true;
    };
  }, [token]);

  if (!token) return <LoadingState />;
  if (error) return <ErrorState message={error} />;
  if (!trip) return <LoadingState />;

  return (
    <TripDetailView
      heading="Shared itinerary"
      trip={trip}
      readOnlyNote="This is a read-only public share page designed for easy viewing and sharing."
      variant="shared"
    />
  );
}
