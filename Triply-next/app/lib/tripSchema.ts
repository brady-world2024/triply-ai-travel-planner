import { z } from "zod";

const nullableString = z.string().nullable().optional().transform((value) => value ?? null);
const nullableUrl = z.string().url().nullable().optional().transform((value) => value ?? null);

export const categoryEnum = z.enum([
  "food",
  "landmark",
  "transport",
  "hotel",
  "nature",
  "shopping",
  "activity",
  "rest",
  "other",
]);
export type Category = z.infer<typeof categoryEnum>;

export const transportModeEnum = z.enum([
  "none",
  "walk",
  "bus",
  "taxi",
  "train",
  "car",
  "ferry",
  "cableCar",
  "flight",
]);
export type TransportMode = z.infer<typeof transportModeEnum>;

export const placeTypeEnum = z.enum([
  "restaurant",
  "cafe",
  "bar",
  "foodCourt",
  "museum",
  "monument",
  "church",
  "cathedral",
  "temple",
  "palace",
  "castle",
  "bridge",
  "tower",
  "square",
  "park",
  "garden",
  "lake",
  "mountain",
  "beach",
  "viewpoint",
  "trail",
  "mall",
  "market",
  "shoppingStreet",
  "show",
  "experience",
  "tour",
  "station",
  "airport",
  "port",
  "neighborhood",
  "district",
  "area",
  "hotel",
  "rest",
  "other",
]);
export type PlaceType = z.infer<typeof placeTypeEnum>;

export const tripPlaceSchema = z.object({
  name: z.string().min(1),
  canonicalName: nullableString,
  placeType: placeTypeEnum.nullable().optional().transform((value) => value ?? null),
  area: nullableString,
  address: nullableString,
  lat: z.number().nullable().optional().transform((value) => value ?? null),
  lng: z.number().nullable().optional().transform((value) => value ?? null),
  mapQuery: nullableString,
});
export type TripPlace = z.infer<typeof tripPlaceSchema>;

export const scheduleItemSchema = z.object({
  time: z.string().min(1),
  title: z.string().min(1),
  category: categoryEnum,
  transportMode: transportModeEnum,
  transfer: z.string(),
  durationMinutes: z.number().int().nonnegative(),
  place: tripPlaceSchema,
  parking: nullableString,
  notes: nullableString,
});
export type ScheduleItem = z.infer<typeof scheduleItemSchema>;

export const dayPlanSchema = z.object({
  day: z.number().int().positive(),
  date: z.string().min(1),
  summary: nullableString,
  schedule: z.array(scheduleItemSchema),
});
export type DayPlan = z.infer<typeof dayPlanSchema>;

export const tripContentSchema = z.object({
  destination: z.string().min(1),
  departDate: nullableString,
  returnDate: nullableString,
  advice: z.string(),
  itinerary: z.array(dayPlanSchema),
});
export type TripData = z.infer<typeof tripContentSchema>;

export const tripCreatedResponseSchema = tripContentSchema.extend({
  tripId: z.string().uuid(),
  shareUrl: z.string().url(),
});
export type TripCreatedResponse = z.infer<typeof tripCreatedResponseSchema>;

export const ownerTripDetailResponseSchema = tripContentSchema.extend({
  tripId: z.string().uuid(),
  createdAt: z.string().min(1),
  shareUrl: nullableUrl,
});
export type OwnerTripDetailResponse = z.infer<typeof ownerTripDetailResponseSchema>;

export const sharedTripDetailResponseSchema = tripContentSchema;
export type SharedTripDetailResponse = z.infer<typeof sharedTripDetailResponseSchema>;

export const tripListItemSchema = z.object({
  id: z.string().uuid(),
  destination: z.string().min(1),
  departDate: nullableString,
  returnDate: nullableString,
  createdAt: z.string().min(1),
  shareUrl: nullableUrl,
});
export const tripListResponseSchema = z.array(tripListItemSchema);
export type TripListItem = z.infer<typeof tripListItemSchema>;

export function formatEnumLabel(value: string | null | undefined): string {
  if (!value) return "";
  return value
    .replace(/([A-Z])/g, " $1")
    .replace(/^./, (char) => char.toUpperCase())
    .trim();
}

export function formatCategoryLabel(category: Category): string {
  return formatEnumLabel(category);
}

export function formatTransportModeLabel(mode: TransportMode): string {
  return formatEnumLabel(mode);
}
