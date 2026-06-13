import { describe, expect, it } from "vitest";

import {
  getCsrfFailureDetails,
  getFieldErrors,
  getRateLimitDetails,
  getTripGenerationUnavailableDetails,
} from "@/app/lib/errors";

describe("error helpers", () => {
  it("extracts retry-after details from rate-limit API errors", () => {
    expect(
      getRateLimitDetails({
        status: 429,
        message: "Too many itinerary requests.",
        data: {
          retryAfterSeconds: 65,
        },
      }),
    ).toEqual({
      message: "Too many itinerary requests.",
      retryAfterSeconds: 65,
    });
  });

  it("extracts csrf failure details with trace ids", () => {
    expect(
      getCsrfFailureDetails({
        status: 400,
        message: "Missing CSRF token.",
        data: {
          error: "csrf_validation_failed",
          traceId: "trace-csrf",
        },
      }),
    ).toEqual({
      message: "Missing CSRF token.",
      traceId: "trace-csrf",
    });
  });

  it("extracts trip generation unavailable details", () => {
    expect(
      getTripGenerationUnavailableDetails({
        status: 503,
        message: "Provider unavailable.",
        retryAfterSeconds: 30,
        data: {
          error: "trip_generation_unavailable",
          traceId: "trace-503",
        },
      }),
    ).toEqual({
      message: "Provider unavailable.",
      retryAfterSeconds: 30,
      traceId: "trace-503",
    });
  });

  it("normalizes array and object field validation payloads", () => {
    expect(
      getFieldErrors({
        message: "Validation failed",
        data: {
          errors: [
            { field: "Destination", message: "Destination required" },
            { field: "ReturnTime", description: "Return date is required" },
          ],
        },
      }),
    ).toEqual({
      destination: "Destination required",
      returnTime: "Return date is required",
    });

    expect(
      getFieldErrors({
        message: "Validation failed",
        data: {
          errors: {
            DepartTime: ["Depart date required"],
            LocalTravel: "Please choose a travel mode",
          },
        },
      }),
    ).toEqual({
      departTime: "Depart date required",
      localTravel: "Please choose a travel mode",
    });
  });
});
