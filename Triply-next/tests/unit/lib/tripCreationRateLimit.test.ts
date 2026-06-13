import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import {
  clearTripCreationRateLimit,
  getTripCreationRateLimitUntil,
  setTripCreationRateLimit,
} from "@/app/lib/tripCreationRateLimit";

const STORAGE_KEY = "triply_trip_creation_rate_limit_until";

describe("trip creation rate-limit storage", () => {
  beforeEach(() => {
    vi.useFakeTimers();
    vi.setSystemTime(new Date("2030-03-01T10:00:00.000Z"));
    window.sessionStorage.clear();
  });

  afterEach(() => {
    vi.useRealTimers();
    window.sessionStorage.clear();
  });

  it("stores rounded retry-after values in session storage", () => {
    const untilMs = setTripCreationRateLimit(64.1);

    expect(untilMs).toBe(Date.now() + 65_000);
    expect(window.sessionStorage.getItem(STORAGE_KEY)).toBe(String(untilMs));
    expect(getTripCreationRateLimitUntil()).toBe(untilMs);
  });

  it("drops expired values when read back", () => {
    window.sessionStorage.setItem(STORAGE_KEY, String(Date.now() - 1_000));

    expect(getTripCreationRateLimitUntil()).toBeNull();
    expect(window.sessionStorage.getItem(STORAGE_KEY)).toBeNull();
  });

  it("clears the stored rate limit explicitly", () => {
    setTripCreationRateLimit(30);
    clearTripCreationRateLimit();

    expect(getTripCreationRateLimitUntil()).toBeNull();
  });
});
