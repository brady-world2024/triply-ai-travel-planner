import type { Page, Request } from "@playwright/test";

import {
  buildSharedTripFromOwnerTrip,
  buildTripCreatedResponse,
  buildTripListFromOwnerTrip,
  SAMPLE_SHARE_TOKEN,
  sampleOwnerTrip,
} from "../../support/tripFixtures";

const API_BASE = process.env.PLAYWRIGHT_API_BASE || "http://localhost:5170";
const CSRF_HEADER = "x-csrf-token";
const CSRF_TOKEN = "playwright-csrf-token";

type MockUser = {
  userId: string;
  email: string;
};

type MockTripListItem = {
  id: string;
  destination: string;
  departDate: string | null;
  returnDate: string | null;
  createdAt: string;
  shareUrl: string | null;
};

type MockOwnerTrip = typeof sampleOwnerTrip;
type MockSharedTrip = ReturnType<typeof buildSharedTripFromOwnerTrip>;
type MockHttpResponse = {
  status: number;
  body: unknown;
  headers?: Record<string, string>;
};

type ApiCall = {
  method: string;
  path: string;
  headers: Record<string, string>;
  body: unknown;
};

export type AuthApiMockOptions = {
  user?: MockUser;
  password?: string;
  startAuthenticated?: boolean;
  allowLogin?: boolean;
  allowRefresh?: boolean;
  failTripsOnceUnauthorized?: boolean;
  trips?: MockTripListItem[];
  ownerTrip?: MockOwnerTrip;
  sharedTrip?: MockSharedTrip;
  advisorFailure?: MockHttpResponse;
  shareResponses?: Record<string, MockHttpResponse>;
};

export type AuthApiMock = {
  calls: ApiCall[];
  state: {
    loggedIn: boolean;
    csrfCount: number;
    loginCount: number;
    logoutCount: number;
    meCount: number;
    refreshCount: number;
    tripsCount: number;
  };
  getCallCount(path: string): number;
  getLastCall(path: string): ApiCall | undefined;
  seedSession(page: Page, token?: string): Promise<void>;
};

function json(status: number, body: unknown) {
  return {
    status,
    contentType: "application/json",
    body: JSON.stringify(body),
  };
}

function withHeaders(
  status: number,
  body: unknown,
  headers?: Record<string, string>,
) {
  return {
    ...json(status, body),
    headers,
  };
}

function unauthorized(message = "Unauthorized") {
  return json(401, {
    error: "unauthorized",
    message,
    traceId: "playwright-trace-401",
  });
}

function csrfFailure() {
  return json(400, {
    error: "csrf_validation_failed",
    message: "Missing CSRF token in Playwright mock.",
    traceId: "playwright-trace-csrf",
  });
}

function readBody(request: Request): unknown {
  try {
    return request.postDataJSON();
  } catch {
    return request.postData() ?? null;
  }
}

function hasCsrf(request: Request): boolean {
  return Boolean(request.headers()[CSRF_HEADER]);
}

function pathOf(url: string): string {
  return new URL(url).pathname;
}

function shareNotFound() {
  return json(404, {
    error: "share_link_not_found",
    message: "Share link not found.",
    traceId: "playwright-share-404",
  });
}

export async function installAuthApiMock(
  page: Page,
  options: AuthApiMockOptions = {},
): Promise<AuthApiMock> {
  const user = options.user ?? {
    userId: "user-playwright",
    email: "traveler@example.com",
  };
  const expectedPassword = options.password ?? "Abcd1234!";
  const ownerTrip = options.ownerTrip ?? sampleOwnerTrip;
  const sharedTrip = options.sharedTrip ?? buildSharedTripFromOwnerTrip(ownerTrip);
  const calls: ApiCall[] = [];

  const state = {
    loggedIn: options.startAuthenticated ?? false,
    csrfCount: 0,
    loginCount: 0,
    logoutCount: 0,
    meCount: 0,
    refreshCount: 0,
    tripsCount: 0,
  };

  let trips401Consumed = false;

  await page.route(`${API_BASE}/**`, async (route) => {
    const request = route.request();
    const path = pathOf(request.url());
    const call: ApiCall = {
      method: request.method(),
      path,
      headers: request.headers(),
      body: readBody(request),
    };
    calls.push(call);

    if (path === "/api/Csrf/token" && request.method() === "GET") {
      state.csrfCount += 1;
      await route.fulfill(
        json(200, {
          requestToken: CSRF_TOKEN,
          headerName: "X-CSRF-TOKEN",
        }),
      );
      return;
    }

    if (path === "/api/Auth/login" && request.method() === "POST") {
      state.loginCount += 1;
      if (!hasCsrf(request)) {
        await route.fulfill(csrfFailure());
        return;
      }

      const payload = call.body as { email?: string; password?: string } | null;
      const validCredentials =
        payload?.email === user.email && payload?.password === expectedPassword;

      if (options.allowLogin === false || !validCredentials) {
        await route.fulfill(unauthorized("Invalid credentials"));
        return;
      }

      state.loggedIn = true;
      await route.fulfill(
        json(200, {
          accessToken: "playwright-login-token",
        }),
      );
      return;
    }

    if (path === "/api/Auth/logout" && request.method() === "POST") {
      state.logoutCount += 1;
      if (!hasCsrf(request)) {
        await route.fulfill(csrfFailure());
        return;
      }

      state.loggedIn = false;
      await route.fulfill(json(200, { ok: true }));
      return;
    }

    if (path === "/api/Auth/refresh" && request.method() === "POST") {
      state.refreshCount += 1;
      if (!hasCsrf(request)) {
        await route.fulfill(csrfFailure());
        return;
      }

      if (options.allowRefresh === false) {
        await route.fulfill(unauthorized("Refresh rejected"));
        return;
      }

      state.loggedIn = true;
      await route.fulfill(
        json(200, {
          accessToken: "playwright-refresh-token",
        }),
      );
      return;
    }

    if (path === "/api/Me" && request.method() === "GET") {
      state.meCount += 1;
      if (!state.loggedIn) {
        await route.fulfill(unauthorized());
        return;
      }

      await route.fulfill(
        json(200, {
          userId: user.userId,
          email: user.email,
        }),
      );
      return;
    }

    if (path === "/api/Trips" && request.method() === "GET") {
      state.tripsCount += 1;

      if (options.failTripsOnceUnauthorized && !trips401Consumed) {
        trips401Consumed = true;
        await route.fulfill(unauthorized("Session expired"));
        return;
      }

      if (!state.loggedIn) {
        await route.fulfill(unauthorized());
        return;
      }

      await route.fulfill(
        json(200, options.trips ?? buildTripListFromOwnerTrip(ownerTrip)),
      );
      return;
    }

    if (path === "/api/Advisor" && request.method() === "POST") {
      if (!state.loggedIn) {
        await route.fulfill(unauthorized());
        return;
      }

      if (!hasCsrf(request)) {
        await route.fulfill(csrfFailure());
        return;
      }

      if (options.advisorFailure) {
        await route.fulfill(
          withHeaders(
            options.advisorFailure.status,
            options.advisorFailure.body,
            options.advisorFailure.headers,
          ),
        );
        return;
      }

      await route.fulfill(json(200, buildTripCreatedResponse(ownerTrip)));
      return;
    }

    if (path === `/api/Trips/${ownerTrip.tripId}` && request.method() === "GET") {
      if (!state.loggedIn) {
        await route.fulfill(unauthorized());
        return;
      }

      await route.fulfill(json(200, ownerTrip));
      return;
    }

    if (path.startsWith("/api/Share/") && request.method() === "GET") {
      const token = decodeURIComponent(path.split("/").pop() ?? "");
      const override = options.shareResponses?.[token];

      if (override) {
        await route.fulfill(withHeaders(override.status, override.body, override.headers));
        return;
      }

      if (token === SAMPLE_SHARE_TOKEN) {
        await route.fulfill(json(200, sharedTrip));
        return;
      }

      await route.fulfill(shareNotFound());
      return;
    }

    await route.fulfill(
      json(404, {
        error: "unmocked_route",
        message: `No Playwright mock configured for ${request.method()} ${path}`,
      }),
    );
  });

  return {
    calls,
    state,
    getCallCount(path: string) {
      return calls.filter((call) => call.path === path).length;
    },
    getLastCall(path: string) {
      return [...calls].reverse().find((call) => call.path === path);
    },
    async seedSession(targetPage: Page, token = "persisted-session-token") {
      await targetPage.addInitScript(({ seededToken }) => {
        window.localStorage.setItem("triply_session", "1");
        window.localStorage.setItem("triply_token", seededToken);
      }, { seededToken: token });
    },
  };
}
