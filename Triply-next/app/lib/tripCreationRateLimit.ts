"use client";

const STORAGE_KEY = "triply_trip_creation_rate_limit_until";

function getStorage(): Storage | null {
  if (typeof window === "undefined") return null;
  return window.sessionStorage;
}

function parseTimestamp(raw: string | null): number | null {
  if (!raw) return null;

  const parsed = Number(raw);
  if (!Number.isFinite(parsed) || parsed <= 0) return null;

  return parsed;
}

export function getTripCreationRateLimitUntil(): number | null {
  const storage = getStorage();
  if (!storage) return null;

  try {
    const untilMs = parseTimestamp(storage.getItem(STORAGE_KEY));
    if (!untilMs) return null;
    if (untilMs <= Date.now()) {
      storage.removeItem(STORAGE_KEY);
      return null;
    }

    return untilMs;
  } catch {
    return null;
  }
}

export function setTripCreationRateLimit(retryAfterSeconds: number): number {
  const safeRetryAfterSeconds = Math.max(1, Math.ceil(retryAfterSeconds));
  const untilMs = Date.now() + safeRetryAfterSeconds * 1000;
  const storage = getStorage();

  if (storage) {
    try {
      storage.setItem(STORAGE_KEY, String(untilMs));
    } catch {
      // Session storage is a UX optimization only. The backend remains authoritative.
    }
  }

  return untilMs;
}

export function clearTripCreationRateLimit(): void {
  const storage = getStorage();
  if (!storage) return;

  try {
    storage.removeItem(STORAGE_KEY);
  } catch {
    // Ignore storage failures; they should not block trip creation.
  }
}
