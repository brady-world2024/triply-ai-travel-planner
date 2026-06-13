import type { ApiError } from "@/app/lib/http";

function isObject(v: unknown): v is Record<string, unknown> {
  return typeof v === "object" && v !== null;
}

function toFieldName(raw: string): string {
  const normalized = raw.trim();
  if (!normalized) return "";
  return normalized.charAt(0).toLowerCase() + normalized.slice(1);
}

export type FieldErrorMap = Record<string, string>;

export function isApiError(err: unknown): err is ApiError {
  if (!isObject(err)) return false;
  return typeof err.message === "string";
}

export function getErrorStatus(err: unknown): number | undefined {
  if (!isApiError(err)) return undefined;
  return typeof err.status === "number" ? err.status : undefined;
}

export function getErrorCode(err: unknown): string | undefined {
  if (!isApiError(err) || !isObject(err.data)) return undefined;
  return typeof err.data.error === "string" ? err.data.error : undefined;
}

export function isUnauthorizedError(err: unknown): boolean {
  return getErrorStatus(err) === 401;
}

export type RateLimitDetails = {
  message: string;
  retryAfterSeconds: number;
};

export type TripGenerationUnavailableDetails = {
  message: string;
  retryAfterSeconds?: number;
  traceId?: string;
};

export type CsrfFailureDetails = {
  message: string;
  traceId?: string;
};

export function getRateLimitDetails(err: unknown): RateLimitDetails | null {
  if (!isApiError(err) || err.status !== 429) return null;

  const retryAfterSeconds =
    typeof err.retryAfterSeconds === "number" && err.retryAfterSeconds > 0
      ? Math.ceil(err.retryAfterSeconds)
      : isObject(err.data) && typeof err.data.retryAfterSeconds === "number" && err.data.retryAfterSeconds > 0
        ? Math.ceil(err.data.retryAfterSeconds)
        : undefined;

  if (!retryAfterSeconds) return null;

  return {
    message: getErrorMessage(
      err,
      "You have reached the trip creation limit. Please wait a moment before creating another trip.",
    ),
    retryAfterSeconds,
  };
}

export function getTripGenerationUnavailableDetails(
  err: unknown,
): TripGenerationUnavailableDetails | null {
  if (!isApiError(err) || err.status !== 503 || !isObject(err.data)) return null;
  if (err.data.error !== "trip_generation_unavailable") return null;

  return {
    message: getErrorMessage(
      err,
      "Trip generation is temporarily unavailable. Please try again shortly.",
    ),
    retryAfterSeconds:
      typeof err.retryAfterSeconds === "number" && err.retryAfterSeconds > 0
        ? Math.ceil(err.retryAfterSeconds)
        : undefined,
    traceId:
      typeof err.data.traceId === "string" && err.data.traceId.trim()
        ? err.data.traceId
        : undefined,
  };
}

export function getCsrfFailureDetails(err: unknown): CsrfFailureDetails | null {
  if (!isApiError(err) || !isObject(err.data)) return null;
  if (err.data.error !== "csrf_validation_failed") return null;

  const status = typeof err.status === "number" ? err.status : undefined;
  if (status !== 400 && status !== 403) return null;

  return {
    message: getErrorMessage(
      err,
      "Your session request could not be validated. Please refresh and try again.",
    ),
    traceId:
      typeof err.data.traceId === "string" && err.data.traceId.trim()
        ? err.data.traceId
        : undefined,
  };
}

export function getErrorMessage(
  err: unknown,
  fallback = "Something went wrong",
): string {
  if (isApiError(err)) return err.message;
  if (err instanceof Error) return err.message;
  if (typeof err === "string") return err;
  return fallback;
}

export function getFieldErrors(err: unknown): FieldErrorMap {
  if (!isApiError(err) || !isObject(err.data)) return {};

  const out: FieldErrorMap = {};
  const data = err.data as Record<string, unknown>;
  const errors = data.errors;

  if (Array.isArray(errors)) {
    for (const item of errors) {
      if (!isObject(item)) continue;
      const fieldRaw = item.field;
      const messageRaw = item.description ?? item.message;
      if (typeof fieldRaw !== "string" || typeof messageRaw !== "string") continue;
      const key = toFieldName(fieldRaw);
      if (!key || out[key]) continue;
      out[key] = messageRaw;
    }
    return out;
  }

  if (isObject(errors)) {
    for (const [k, v] of Object.entries(errors)) {
      const key = toFieldName(k);
      if (!key || out[key]) continue;

      if (typeof v === "string") {
        out[key] = v;
        continue;
      }
      if (Array.isArray(v)) {
        const first = v.find((x) => typeof x === "string");
        if (typeof first === "string") out[key] = first;
      }
    }
  }

  return out;
}
