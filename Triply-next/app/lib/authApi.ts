// app/lib/authApi.ts
import { invalidateCsrfToken } from "@/app/lib/csrf";
import { http, refreshCsrfToken } from "@/app/lib/http";
import {
  clearAccessToken,
  logoutClient,
  markLoggedIn,
  setAccessToken,
} from "@/app/lib/authClient";
import type { ApiError } from "@/app/lib/http";

function isRecord(v: unknown): v is Record<string, unknown> {
  return typeof v === "object" && v !== null;
}

export type RegisterPayload = {
  email: string;
  password: string;
  confirmPassword: string;
};

export async function register(payload: RegisterPayload) {
  await http.post("/api/Auth/register", {
    email: payload.email.trim(),
    password: payload.password,
    confirmPassword: payload.confirmPassword,
  });
}

export async function login(email: string, password: string) {
  invalidateMeCache();
  const resp = await http.post("/api/Auth/login", { email, password });

  const data: unknown = resp.data;
  const token =
    isRecord(data) && typeof data.token === "string"
      ? data.token
      : isRecord(data) && typeof data.accessToken === "string"
        ? data.accessToken
        : undefined;

  // Support both auth modes:
  // 1) Token in response body (legacy)
  // 2) HttpOnly cookie set by backend (recommended)
  if (token) setAccessToken(token);
  else {
    clearAccessToken();
    markLoggedIn();
  }

  invalidateCsrfToken();
  await refreshCsrfToken(true).catch(() => null);
}

export async function refreshSession() {
  const resp = await http.post(
    "/api/Auth/refresh",
    null,
    { headers: { "x-skip-auth-refresh": "1" } },
  );

  const data: unknown = resp.data;
  const token =
    isRecord(data) && typeof data.token === "string"
      ? data.token
      : isRecord(data) && typeof data.accessToken === "string"
        ? data.accessToken
        : undefined;

  if (token) setAccessToken(token);
  else {
    clearAccessToken();
    markLoggedIn();
  }

  invalidateCsrfToken();
  await refreshCsrfToken(true).catch(() => null);
}

type MeResponse = {
  userId: string;
  email: string;
};

type GetMeOptionalOptions = {
  force?: boolean;
};

const DEFAULT_ME_CACHE_TTL_MS = 5 * 60 * 1000;
const ME_CACHE_TTL_MS = (() => {
  const raw = process.env.NEXT_PUBLIC_ME_CACHE_TTL_MS;
  const parsed = raw ? Number(raw) : NaN;
  if (!Number.isFinite(parsed) || parsed <= 0) return DEFAULT_ME_CACHE_TTL_MS;
  return Math.floor(parsed);
})();

const meCache: {
  value: MeResponse | null;
  fetchedAt: number;
  inFlight: Promise<MeResponse | null> | null;
} = {
  value: null,
  fetchedAt: 0,
  inFlight: null,
};

function hasFreshMeCache(): boolean {
  if (meCache.fetchedAt <= 0) return false;
  return Date.now() - meCache.fetchedAt < ME_CACHE_TTL_MS;
}

function writeMeCache(value: MeResponse | null) {
  meCache.value = value;
  meCache.fetchedAt = Date.now();
}

export function invalidateMeCache() {
  meCache.value = null;
  meCache.fetchedAt = 0;
  meCache.inFlight = null;
}

export async function getMeOptional(options?: GetMeOptionalOptions): Promise<MeResponse | null> {
  const force = options?.force === true;
  if (!force && hasFreshMeCache()) {
    return meCache.value;
  }

  if (meCache.inFlight) {
    return meCache.inFlight;
  }

  meCache.inFlight = (async () => {
    try {
      const resp = await http.get("/api/Me", {
        headers: {
          "x-skip-auth-redirect": "1",
        },
      });
      const data = resp.data as Partial<MeResponse>;
      if (!data?.userId || !data?.email) {
        writeMeCache(null);
        return null;
      }

      const me = { userId: data.userId, email: data.email };
      writeMeCache(me);
      // Avoid an event loop: MainNav listens to "triply:auth" and also calls getMeOptional.
      // We only need to keep a local session hint here, not broadcast another auth event.
      markLoggedIn({ notify: false });
      return me;
    } catch (e: unknown) {
      const apiErr = e as Partial<ApiError> | null;
      if (apiErr?.status === 401) {
        invalidateMeCache();
        logoutClient();
      }
      if (hasFreshMeCache()) return meCache.value;
      return null;
    } finally {
      meCache.inFlight = null;
    }
  })();

  return meCache.inFlight;
}

export async function logout() {
  try {
    await http.post(
      "/api/Auth/logout",
      null,
      {
        headers: {
          "x-skip-auth-refresh": "1",
          "x-skip-auth-redirect": "1",
        },
      },
    );
  } catch {
    // Some backends may not expose a logout endpoint yet.
  } finally {
    invalidateMeCache();
    invalidateCsrfToken();
    logoutClient();
    await refreshCsrfToken(true).catch(() => null);
  }
}
