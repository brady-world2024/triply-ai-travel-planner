"use client";

import { useEffect, useMemo, useRef, useState, useSyncExternalStore } from "react";
import { useRouter } from "next/navigation";
import { Controller, useForm, useWatch } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import {
  BriefcaseBusiness,
  BusFront,
  CalendarRange,
  CarFront,
  Compass,
  Landmark,
  Leaf,
  MapPinned,
  Navigation,
  Route,
  ShoppingBag,
  SunMedium,
  Trees,
} from "lucide-react";
import { toast } from "sonner";

import { postTrip } from "@/app/lib/api";
import {
  getCsrfFailureDetails,
  getErrorMessage,
  getFieldErrors,
  getRateLimitDetails,
  getTripGenerationUnavailableDetails,
  isUnauthorizedError,
} from "@/app/lib/errors";
import {
  getDateInputMin,
  tripRequestSchema,
  type TripRequestFormValues,
} from "@/app/validationSchemas/trip";
import {
  clearTripCreationRateLimit,
  getTripCreationRateLimitUntil,
  setTripCreationRateLimit,
} from "@/app/lib/tripCreationRateLimit";

import SelectionCardGroup, {
  type SelectionCardOption,
} from "@/app/components/SelectionCardGroup";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { cn } from "@/lib/utils";

export type TripFormPrefillRequest = {
  destination: string;
  requestId: number;
};

const emptySubscribe = () => () => {};

function formatRetryCountdown(totalSeconds: number): string {
  const safeSeconds = Math.max(0, totalSeconds);
  const minutes = Math.floor(safeSeconds / 60);
  const seconds = safeSeconds % 60;
  return `${String(minutes).padStart(2, "0")}:${String(seconds).padStart(2, "0")}`;
}

function formatDateRangeLabel(start?: string, end?: string) {
  if (start && end) return `${start} - ${end}`;
  return start || end || "Choose your travel window";
}

const preferenceOptions: SelectionCardOption<TripRequestFormValues["preference"]>[] = [
  {
    value: "CompactTravel",
    label: "Compact",
    description: "See more with a tighter daily rhythm.",
    icon: Route,
    eyebrow: "Pace",
  },
  {
    value: "RelaxedTravel",
    label: "Relaxed",
    description: "Slow the plan down and leave more breathing room.",
    icon: Leaf,
    eyebrow: "Pace",
  },
  {
    value: "HybridTravel",
    label: "Hybrid",
    description: "Balance highlights and downtime.",
    icon: Compass,
    eyebrow: "Pace",
  },
];

const themeOptions: SelectionCardOption<TripRequestFormValues["theme"]>[] = [
  {
    value: "LeisureTravel",
    label: "Leisure",
    description: "Easygoing days with food, neighborhoods, and scenic moments.",
    icon: SunMedium,
  },
  {
    value: "CultureTravel",
    label: "Culture",
    description: "Museums, landmarks, and city character.",
    icon: Landmark,
  },
  {
    value: "NatureTravel",
    label: "Nature",
    description: "Scenery, viewpoints, and outdoor stops come forward.",
    icon: Trees,
  },
  {
    value: "AdventureTravel",
    label: "Adventure",
    description: "More active movement and energetic stops.",
    icon: MapPinned,
  },
  {
    value: "BusinessTravel",
    label: "Business",
    description: "Practical routing around a tighter work schedule.",
    icon: BriefcaseBusiness,
  },
  {
    value: "ShoppingTravel",
    label: "Shopping",
    description: "Markets, shopping streets, and browse-worthy districts.",
    icon: ShoppingBag,
  },
];

const travelOptions: SelectionCardOption<TripRequestFormValues["localTravel"]>[] = [
  {
    value: "SelfDriving",
    label: "Self-driving",
    description: "Wider coverage and easier movement between areas.",
    icon: CarFront,
  },
  {
    value: "PublicTransportation",
    label: "Public transport",
    description: "Transit-friendly routing with tighter clustering.",
    icon: BusFront,
  },
  {
    value: "Taxi",
    label: "Taxi",
    description: "A lower-friction option when convenience matters most.",
    icon: Navigation,
  },
];

export default function TripForm({
  prefillRequest,
}: {
  prefillRequest?: TripFormPrefillRequest | null;
}) {
  const router = useRouter();
  const isHydrated = useSyncExternalStore(
    emptySubscribe,
    () => true,
    () => false,
  );
  const [rateLimitUntilMs, setRateLimitUntilMs] = useState<number | null>(null);
  const [clockMs, setClockMs] = useState(() => Date.now());
  const [serviceUnavailableMessage, setServiceUnavailableMessage] = useState<string | null>(null);
  const formRef = useRef<HTMLFormElement | null>(null);
  const destinationInputRef = useRef<HTMLInputElement | null>(null);

  const {
    register,
    control,
    handleSubmit,
    clearErrors,
    setError,
    setValue,
    formState: { errors, isSubmitting },
  } = useForm<TripRequestFormValues>({
    resolver: zodResolver(tripRequestSchema),
    mode: "onChange",
    reValidateMode: "onChange",
    defaultValues: {
      preference: "CompactTravel",
      theme: "LeisureTravel",
      localTravel: "SelfDriving",
    },
  });

  const destinationRegister = register("destination");

  const todayMin = useMemo(() => getDateInputMin(), []);
  const departValue = useWatch({ control, name: "departTime" });
  const returnValue = useWatch({ control, name: "returnTime" });

  const returnMin = useMemo(() => {
    if (typeof departValue === "string" && departValue > todayMin) {
      return departValue;
    }
    return todayMin;
  }, [departValue, todayMin]);

  useEffect(() => {
    const syncFromStorage = window.setTimeout(() => {
      setRateLimitUntilMs(getTripCreationRateLimitUntil());
      setClockMs(Date.now());
    }, 0);

    return () => {
      window.clearTimeout(syncFromStorage);
    };
  }, []);

  useEffect(() => {
    if (!rateLimitUntilMs) return;

    const tick = () => {
      const now = Date.now();
      setClockMs(now);

      if (rateLimitUntilMs <= now) {
        clearTripCreationRateLimit();
        setRateLimitUntilMs(null);
      }
    };

    const initialTick = window.setTimeout(tick, 0);
    const timer = window.setInterval(() => {
      tick();
    }, 1000);

    return () => {
      window.clearTimeout(initialTick);
      window.clearInterval(timer);
    };
  }, [rateLimitUntilMs]);

  useEffect(() => {
    if (!prefillRequest?.destination?.trim()) return;

    const nextDestination = prefillRequest.destination.trim();
    setValue("destination", nextDestination, {
      shouldDirty: true,
      shouldTouch: true,
      shouldValidate: true,
    });
    clearErrors("destination");

    const rafId = window.requestAnimationFrame(() => {
      formRef.current?.scrollIntoView({ behavior: "smooth", block: "start" });
      destinationInputRef.current?.focus();
      destinationInputRef.current?.select();
    });

    return () => {
      window.cancelAnimationFrame(rafId);
    };
  }, [clearErrors, prefillRequest, setValue]);

  const rateLimitRemainingSeconds = useMemo(() => {
    if (!rateLimitUntilMs) return 0;
    return Math.max(0, Math.ceil((rateLimitUntilMs - clockMs) / 1000));
  }, [clockMs, rateLimitUntilMs]);

  const isRateLimited = rateLimitRemainingSeconds > 0;

  const onSubmit = async (values: TripRequestFormValues) => {
    if (isRateLimited) return;

    try {
      setServiceUnavailableMessage(null);
      clearTripCreationRateLimit();
      setRateLimitUntilMs(null);
      const { tripId } = await postTrip(values);

      toast.success("Trip created");
      router.push(`/trip/${tripId}`);
    } catch (e: unknown) {
      if (isUnauthorizedError(e)) return;

      const rateLimit = getRateLimitDetails(e);
      if (rateLimit) {
        setRateLimitUntilMs(setTripCreationRateLimit(rateLimit.retryAfterSeconds));
        toast.error("Trip creation limit reached", {
          description: `${rateLimit.message} Try again in ${formatRetryCountdown(rateLimit.retryAfterSeconds)}.`,
        });
        return;
      }

      const tripUnavailable = getTripGenerationUnavailableDetails(e);
      if (tripUnavailable) {
        const description = tripUnavailable.retryAfterSeconds
          ? `${tripUnavailable.message} Try again in ${formatRetryCountdown(tripUnavailable.retryAfterSeconds)}.`
          : tripUnavailable.message;

        setServiceUnavailableMessage(description);
        toast.error("Trip generation unavailable", { description });
        return;
      }

      const csrfFailure = getCsrfFailureDetails(e);
      if (csrfFailure) {
        setServiceUnavailableMessage(csrfFailure.message);
        toast.error("Request validation failed", {
          description: csrfFailure.message,
        });
        return;
      }

      const fieldErrors = getFieldErrors(e);
      (
        Object.entries(fieldErrors) as Array<[keyof TripRequestFormValues, string]>
      ).forEach(([field, message]) => {
        setError(field, { type: "server", message });
      });

      if (Object.keys(fieldErrors).length === 0) {
        const msg = getErrorMessage(e, "Create failed");
        toast.error("Create failed", { description: msg });
      }
    }
  };

  return (
    <form ref={formRef} onSubmit={handleSubmit(onSubmit)} className="space-y-6 sm:space-y-7">
      <div className="space-y-2 px-1 sm:px-0">
        <p className="triply-kicker">Create a trip brief</p>
        <h2 className="font-display text-[1.95rem] leading-[1.02] text-foreground sm:text-[2.35rem]">
          Build the trip.
        </h2>
      </div>

      <section className="triply-subtle-panel overflow-hidden p-5 sm:p-6">
        <div className="grid gap-6">
          <div className="grid gap-5 lg:grid-cols-[minmax(0,1.08fr)_minmax(0,0.92fr)] lg:items-start">
            <div className="space-y-2">
              <Label htmlFor="destination" className="text-sm font-semibold text-foreground">
                Destination
              </Label>
              <Input
                id="destination"
                placeholder="Where do you want to go?"
                aria-invalid={!!errors.destination}
                className={cn(errors.destination ? "border-destructive/70 focus-visible:ring-destructive/40" : "")}
                {...destinationRegister}
                ref={(node) => {
                  destinationRegister.ref(node);
                  destinationInputRef.current = node;
                }}
              />
              {errors.destination ? (
                <p className="text-sm text-destructive">{errors.destination.message}</p>
              ) : (
                <p className="text-sm leading-6 text-muted-foreground">
                  City, region, or district.
                </p>
              )}
            </div>

            <div className="rounded-[24px] border border-border/70 bg-white/78 p-4 shadow-[0_12px_28px_rgba(35,33,28,0.05)] sm:p-5">
              <div className="flex items-center gap-2 text-sm font-semibold text-foreground">
                <CalendarRange className="h-4 w-4 text-primary" />
                Travel window
              </div>
              <div className="mt-4 rounded-[20px] border border-border/70 bg-background/90 px-4 py-3 text-sm font-medium text-foreground">
                {formatDateRangeLabel(departValue, returnValue)}
              </div>

              <div className="mt-4 grid gap-4 sm:grid-cols-2">
                <div className="grid gap-2">
                  <Label htmlFor="departTime" className="text-sm font-semibold text-foreground">
                    Depart
                  </Label>
                  <Input
                    id="departTime"
                    type="date"
                    min={todayMin}
                    aria-invalid={!!errors.departTime}
                    className={cn(errors.departTime ? "border-destructive/70 focus-visible:ring-destructive/40" : "")}
                    {...register("departTime")}
                  />
                  {errors.departTime ? (
                    <p className="text-sm text-destructive">{errors.departTime.message}</p>
                  ) : null}
                </div>

                <div className="grid gap-2">
                  <Label htmlFor="returnTime" className="text-sm font-semibold text-foreground">
                    Return
                  </Label>
                  <Input
                    id="returnTime"
                    type="date"
                    min={returnMin}
                    aria-invalid={!!errors.returnTime}
                    className={cn(errors.returnTime ? "border-destructive/70 focus-visible:ring-destructive/40" : "")}
                    {...register("returnTime")}
                  />
                  {errors.returnTime ? (
                    <p className="text-sm text-destructive">{errors.returnTime.message}</p>
                  ) : null}
                </div>
              </div>
            </div>
          </div>
        </div>
      </section>

      <section className="triply-subtle-panel space-y-6 p-5 sm:p-6">
        <Controller
          control={control}
          name="preference"
          render={({ field }) => (
            <SelectionCardGroup
              legend="Pace"
              value={field.value}
              onChange={field.onChange}
              options={preferenceOptions}
              className="md:grid-cols-3"
            />
          )}
        />

        <div className="triply-fade-divider h-px" />

        <Controller
          control={control}
          name="theme"
          render={({ field }) => (
            <SelectionCardGroup
              legend="Theme"
              value={field.value}
              onChange={field.onChange}
              options={themeOptions}
            />
          )}
        />

        <div className="triply-fade-divider h-px" />

        <Controller
          control={control}
          name="localTravel"
          render={({ field }) => (
            <SelectionCardGroup
              legend="Local movement"
              value={field.value}
              onChange={field.onChange}
              options={travelOptions}
              className="md:grid-cols-3"
            />
          )}
        />
      </section>

      <section className="triply-subtle-panel p-5 sm:p-6">
        <div className="grid gap-4">
          {isRateLimited ? (
            <div className="rounded-[22px] border border-amber-200 bg-amber-50/95 px-4 py-4 text-sm text-amber-950">
              <p className="font-semibold">You have reached the trip creation limit.</p>
              <p className="mt-1 leading-6">Please wait a moment before creating another trip.</p>
              <p className="mt-2 font-medium">
                Try again in {formatRetryCountdown(rateLimitRemainingSeconds)}
              </p>
            </div>
          ) : null}

          {!isRateLimited && serviceUnavailableMessage ? (
            <div className="rounded-[22px] border border-orange-200 bg-orange-50/95 px-4 py-4 text-sm text-orange-950">
              <p className="font-semibold">Trip generation is temporarily unavailable.</p>
              <p className="mt-1 leading-6">{serviceUnavailableMessage}</p>
            </div>
          ) : null}

          <div className="flex justify-end">
            <Button
              type="submit"
              size="lg"
              disabled={!isHydrated || isSubmitting || isRateLimited}
              className="h-12 w-full text-sm font-semibold sm:w-auto sm:min-w-[220px]"
            >
              {isSubmitting ? "Creating trip..." : "Create itinerary"}
            </Button>
          </div>
        </div>
      </section>
    </form>
  );
}
