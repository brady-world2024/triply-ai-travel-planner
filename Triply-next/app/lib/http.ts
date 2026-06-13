// app/lib/http.ts
import axios, {
  AxiosError,
  AxiosHeaders,
  AxiosInstance,
  InternalAxiosRequestConfig,
} from "axios";
import { getAccessToken, hasSessionHint, markLoggedIn } from "@/app/lib/authClient";
import {
  getOrLoadCsrfToken,
  invalidateCsrfToken,
  normalizeCsrfTokenPayload,
  shouldAttachCsrf,
} from "@/app/lib/csrf";
import { handleUnauthorized } from "@/app/lib/requireAuth";
import { logApiFailure } from "@/app/lib/telemetry";

export const API_BASE =
  process.env.NEXT_PUBLIC_API_BASE?.trim() || "http://localhost:5170";

export type ApiError = {
  message: string;
  status?: number;
  data?: unknown;
  code?: string;
  requestId?: string;
  retryAfterSeconds?: number;
};

const AUTH_PATHS = ["/login", "/register"];
const AUTH_API_PATHS = [
  "/api/Auth/login",
  "/api/Auth/register",
  "/api/Auth/refresh",
  "/api/Auth/logout",
];
const SEND_LEGACY_BEARER =
  process.env.NEXT_PUBLIC_AUTH_BEARER_LEGACY === "true";
const SKIP_AUTH_REFRESH_HEADER = "x-skip-auth-refresh";
const SKIP_AUTH_REDIRECT_HEADER = "x-skip-auth-redirect";
const SKIP_CSRF_HEADER = "x-skip-csrf";
const CORRELATION_ID_HEADER = "x-correlation-id";
const CSRF_API_PATH = "/api/Csrf/token";

type RetriableRequestConfig = InternalAxiosRequestConfig & {
  _retry?: boolean;
  _skipAuthRefresh?: boolean;
  _skipAuthRedirect?: boolean;
  _skipCsrf?: boolean;
};

const refreshClient = axios.create({
  baseURL: API_BASE,
  timeout: 20_000,
  headers: { "Content-Type": "application/json" },
  withCredentials: true,
});

let refreshInFlight: Promise<boolean> | null = null;

function isAuthPath(pathname: string): boolean {
  return AUTH_PATHS.some((p) => pathname.startsWith(p));
}

function isAuthApiPath(url?: string): boolean {
  if (!url) return false;
  return AUTH_API_PATHS.some((p) => url.includes(p));
}

function pathWithoutQuery(url?: string): string {
  if (!url) return "";
  const q = url.indexOf("?");
  return q >= 0 ? url.slice(0, q) : url;
}

function isRecord(v: unknown): v is Record<string, unknown> {
  return typeof v === "object" && v !== null;
}

function readHeaderValue(headers: unknown, key: string): string | undefined {
  if (!headers) return undefined;
  if (headers instanceof AxiosHeaders) {
    const v = headers.get(key);
    if (typeof v === "string") return v;
    if (Array.isArray(v)) return v[0];
    return undefined;
  }
  const r = headers as Record<string, unknown>;
  const direct = r[key] ?? r[key.toLowerCase()];
  return typeof direct === "string" ? direct : undefined;
}

function removeHeader(config: InternalAxiosRequestConfig, key: string) {
  if (!config.headers) return;
  if (config.headers instanceof AxiosHeaders) {
    config.headers.delete(key);
    return;
  }

  const h = config.headers as Record<string, unknown>;
  delete h[key];
  delete h[key.toLowerCase()];
}

function setHeader(
  config: InternalAxiosRequestConfig,
  key: string,
  value: string,
) {
  if (!config.headers) {
    config.headers = new AxiosHeaders();
  }
  if (config.headers instanceof AxiosHeaders) {
    config.headers.set(key, value);
    return;
  }

  const h = config.headers as Record<string, unknown>;
  h[key] = value;
}

function getApiErrorCode(data: unknown): string | undefined {
  if (!isRecord(data)) return undefined;
  return typeof data.error === "string" ? data.error : undefined;
}

function generateCorrelationId(): string {
  if (
    typeof globalThis !== "undefined"
    && typeof globalThis.crypto !== "undefined"
    && typeof globalThis.crypto.randomUUID === "function"
  ) {
    return globalThis.crypto.randomUUID().replace(/-/g, "");
  }

  return `${Date.now().toString(36)}${Math.random().toString(36).slice(2, 10)}`;
}

function hasInternalFlag(config: InternalAxiosRequestConfig | undefined, key: string) {
  if (!config) return false;
  const raw = readHeaderValue(config.headers, key);
  return raw === "1" || raw === "true";
}

async function refreshAccessToken(): Promise<boolean> {
  if (!refreshInFlight) {
    refreshInFlight = refreshClient
      .post("/api/Auth/refresh", null, {
        headers: {
          [SKIP_AUTH_REFRESH_HEADER]: "1",
          [SKIP_AUTH_REDIRECT_HEADER]: "1",
        },
      })
      .then(async () => {
        markLoggedIn();
        invalidateCsrfToken();
        await refreshCsrfToken(true).catch(() => null);
        return true;
      })
      .catch(async (err) => {
        const apiErr = toApiError(err);
        if (getApiErrorCode(apiErr.data) === "csrf_validation_failed") {
          invalidateCsrfToken();
          try {
            await refreshCsrfToken(true);
            await refreshClient.post("/api/Auth/refresh", null, {
              headers: {
                [SKIP_AUTH_REFRESH_HEADER]: "1",
                [SKIP_AUTH_REDIRECT_HEADER]: "1",
              },
            });
            markLoggedIn();
            invalidateCsrfToken();
            await refreshCsrfToken(true).catch(() => null);
            return true;
          } catch {
            return false;
          }
        }

        return false;
      })
      .finally(() => {
        refreshInFlight = null;
      });
  }

  return refreshInFlight;
}

function getMessageFromData(data: unknown): string | null {
  if (!isRecord(data)) return null;
  const m = data.message ?? data.error;
  return typeof m === "string" ? m : null;
}

function getRetryAfterSeconds(data: unknown, headers: unknown): number | undefined {
  if (isRecord(data)) {
    const raw = data.retryAfterSeconds;
    if (typeof raw === "number" && Number.isFinite(raw) && raw > 0) {
      return Math.ceil(raw);
    }
    if (typeof raw === "string") {
      const parsed = Number(raw);
      if (Number.isFinite(parsed) && parsed > 0) return Math.ceil(parsed);
    }
  }

  const headerValue = readHeaderValue(headers, "retry-after");
  if (!headerValue) return undefined;

  const parsedHeader = Number(headerValue);
  if (Number.isFinite(parsedHeader) && parsedHeader > 0) {
    return Math.ceil(parsedHeader);
  }

  return undefined;
}

function toApiError(err: unknown): ApiError {
  if (axios.isAxiosError(err)) {
    const e = err as AxiosError<unknown>;
    const status = e.response?.status;
    const data = e.response?.data;
    const traceIdFromBody =
      isRecord(data) && typeof data.traceId === "string"
        ? data.traceId
        : isRecord(data) && typeof data.traceID === "string"
          ? data.traceID
          : undefined;
    const requestId =
      traceIdFromBody ||
      (e.response?.headers?.["x-trace-id"] as string | undefined) ||
      (e.response?.headers?.["x-request-id"] as string | undefined) ||
      (e.response?.headers?.["traceparent"] as string | undefined);
    const retryAfterSeconds = getRetryAfterSeconds(data, e.response?.headers);

    return {
      message: getMessageFromData(data) ?? e.message,
      status,
      data,
      code: getApiErrorCode(data) ?? e.code,
      requestId,
      retryAfterSeconds,
    };
  }
  if (err instanceof Error) return { message: err.message };
  return { message: "Unknown error" };
}

export function createHttpClient(): AxiosInstance {
  const client = axios.create({
    baseURL: API_BASE,
    timeout: 60_000,
    headers: { "Content-Type": "application/json" },
    withCredentials: true,
  });

  client.interceptors.request.use(async (config) => {
    const c = config as RetriableRequestConfig;
    c._skipAuthRedirect = hasInternalFlag(config, SKIP_AUTH_REDIRECT_HEADER);
    c._skipAuthRefresh = hasInternalFlag(config, SKIP_AUTH_REFRESH_HEADER);
    c._skipCsrf = hasInternalFlag(config, SKIP_CSRF_HEADER);

    removeHeader(config, SKIP_AUTH_REDIRECT_HEADER);
    removeHeader(config, SKIP_AUTH_REFRESH_HEADER);
    removeHeader(config, SKIP_CSRF_HEADER);

    const existingCorrelationId = readHeaderValue(config.headers, CORRELATION_ID_HEADER);
    if (!existingCorrelationId) {
      setHeader(config, CORRELATION_ID_HEADER, generateCorrelationId());
    }

    const token = getAccessToken();
    if (SEND_LEGACY_BEARER && token) {
      config.headers = config.headers ?? {};
      config.headers.Authorization = `Bearer ${token}`;
    }

    if (!c._skipCsrf && shouldAttachCsrf(config.method)) {
      const csrf = await getOrLoadCsrfToken(
        async () => {
          const response = await client.get(CSRF_API_PATH, {
            headers: {
              [SKIP_AUTH_REFRESH_HEADER]: "1",
              [SKIP_AUTH_REDIRECT_HEADER]: "1",
              [SKIP_CSRF_HEADER]: "1",
            },
          });
          return normalizeCsrfTokenPayload(response.data);
        },
        false,
      );

      if (csrf) {
        setHeader(config, csrf.headerName, csrf.requestToken);
      }
    }

    return config;
  });

  client.interceptors.response.use(
    (resp) => resp,
    async (err) => {
      const apiErr = toApiError(err);
      const original = err?.config as RetriableRequestConfig | undefined;
      const skipRedirect = original?._skipAuthRedirect === true;
      const skipRefresh = original?._skipAuthRefresh === true;

      if (getApiErrorCode(apiErr.data) === "csrf_validation_failed") {
        invalidateCsrfToken();
      }

      if (typeof window !== "undefined") {
        const endpoint = original?.url ?? "";
        const endpointPath = pathWithoutQuery(endpoint);
        const expectedAuthFailure =
          apiErr.status === 401
          && (endpointPath === "/api/Me" || isAuthApiPath(endpointPath));

        const logLevel =
          expectedAuthFailure || (typeof apiErr.status === "number" && apiErr.status < 500)
            ? "warn"
            : "error";

        logApiFailure({
          endpoint,
          method: original?.method?.toUpperCase(),
          status: apiErr.status,
          traceId: apiErr.requestId,
          message: apiErr.message,
          level: logLevel,
          expected: expectedAuthFailure,
        });
      }

      if (apiErr.status === 401 && typeof window !== "undefined") {
        const path = window.location.pathname;
        const inAuthPage = isAuthPath(path);
        const fromAuthApi = isAuthApiPath(original?.url);
        const canRetry = !!original && original._retry !== true;
        const canTryRefresh = hasSessionHint();

        if (!inAuthPage && !fromAuthApi && !skipRefresh && canTryRefresh && canRetry && original) {
          original._retry = true;
          const refreshed = await refreshAccessToken();
          if (refreshed) return client.request(original);
        }

        if (!inAuthPage && !skipRedirect) {
          handleUnauthorized();
        }
      }

      return Promise.reject(apiErr);
    },
  );

  return client;
}

export const http = createHttpClient();
void refreshClient.interceptors.request.use(async (config) => {
  const c = config as RetriableRequestConfig;
  c._skipAuthRedirect = hasInternalFlag(config, SKIP_AUTH_REDIRECT_HEADER);
  c._skipAuthRefresh = hasInternalFlag(config, SKIP_AUTH_REFRESH_HEADER);
  c._skipCsrf = hasInternalFlag(config, SKIP_CSRF_HEADER);

  removeHeader(config, SKIP_AUTH_REDIRECT_HEADER);
  removeHeader(config, SKIP_AUTH_REFRESH_HEADER);
  removeHeader(config, SKIP_CSRF_HEADER);

  const existingCorrelationId = readHeaderValue(config.headers, CORRELATION_ID_HEADER);
  if (!existingCorrelationId) {
    setHeader(config, CORRELATION_ID_HEADER, generateCorrelationId());
  }

  if (!c._skipCsrf && shouldAttachCsrf(config.method)) {
    const csrf = await getOrLoadCsrfToken(
      async () => {
        const response = await refreshClient.get(CSRF_API_PATH, {
          headers: {
            [SKIP_AUTH_REFRESH_HEADER]: "1",
            [SKIP_AUTH_REDIRECT_HEADER]: "1",
            [SKIP_CSRF_HEADER]: "1",
          },
        });
        return normalizeCsrfTokenPayload(response.data);
      },
      false,
    );

    if (csrf) {
      setHeader(config, csrf.headerName, csrf.requestToken);
    }
  }

  return config;
});

export async function refreshCsrfToken(force = true) {
  return getOrLoadCsrfToken(
    async () => {
      const response = await refreshClient.get(CSRF_API_PATH, {
        headers: {
          [SKIP_AUTH_REFRESH_HEADER]: "1",
          [SKIP_AUTH_REDIRECT_HEADER]: "1",
          [SKIP_CSRF_HEADER]: "1",
        },
      });
      return normalizeCsrfTokenPayload(response.data);
    },
    force,
  );
}
