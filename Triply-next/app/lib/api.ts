import { http } from "@/app/lib/http";
import {
  ownerTripDetailResponseSchema,
  sharedTripDetailResponseSchema,
  tripCreatedResponseSchema,
  tripListResponseSchema,
  type OwnerTripDetailResponse,
  type SharedTripDetailResponse,
  type TripCreatedResponse,
  type TripListItem,
} from "@/app/lib/tripSchema";

export async function postTrip(values: unknown): Promise<TripCreatedResponse> {
  const resp = await http.post("/api/Advisor", values);
  return tripCreatedResponseSchema.parse(resp.data);
}

export async function getOwnerTrip(tripId: string): Promise<OwnerTripDetailResponse> {
  const resp = await http.get(`/api/Trips/${encodeURIComponent(tripId)}`);
  return ownerTripDetailResponseSchema.parse(resp.data);
}

export async function getSharedTrip(token: string): Promise<SharedTripDetailResponse> {
  const resp = await http.get(`/api/Share/${encodeURIComponent(token)}`);
  return sharedTripDetailResponseSchema.parse(resp.data);
}

export async function listTrips(take = 20): Promise<TripListItem[]> {
  const safeTake = Math.min(Math.max(take, 1), 100);
  const resp = await http.get("/api/Trips", { params: { take: safeTake } });
  return tripListResponseSchema.parse(resp.data);
}
