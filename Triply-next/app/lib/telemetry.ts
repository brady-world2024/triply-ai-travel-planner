"use client";

export type TelemetryLevel = "info" | "warn" | "error";

type ApiFailurePayload = {
  endpoint: string;
  method?: string;
  status?: number;
  traceId?: string;
  message?: string;
  level?: TelemetryLevel;
  expected?: boolean;
};

type UiFailurePayload = {
  event: string;
  reason: string;
  details?: Record<string, unknown>;
};

type SentryScope = {
  setTag?: (key: string, value: string) => void;
  setContext?: (name: string, context: Record<string, unknown>) => void;
  setLevel?: (level: string) => void;
};

type SentryLike = {
  init?: (options: Record<string, unknown>) => void;
  captureException?: (error: unknown) => void;
  captureMessage?: (message: string) => void;
  withScope?: (callback: (scope: SentryScope) => void) => void;
};

declare global {
  interface Window {
    Sentry?: SentryLike;
  }
}

const sentryDsn = process.env.NEXT_PUBLIC_SENTRY_DSN?.trim() ?? "";
const sentryEnvironment =
  process.env.NEXT_PUBLIC_APP_ENV?.trim() ||
  process.env.NODE_ENV ||
  "development";

let sentryInitialized = false;

function toErrorMessage(err: unknown): string {
  if (err instanceof Error) return err.message;
  if (typeof err === "string") return err;
  return "unknown";
}

function emit(level: TelemetryLevel, event: string, payload: Record<string, unknown>) {
  const isDev = process.env.NODE_ENV !== "production";
  const entry = {
    ts: new Date().toISOString(),
    level,
    event,
    ...payload,
  };

  if (level === "error") {
    // Next.js dev overlay is very noisy for expected API/auth errors.
    // Keep full error semantics in production, but avoid blocking overlay in dev.
    if (isDev) console.warn(entry);
    else console.error(entry);
    return;
  }
  if (level === "warn") {
    console.warn(entry);
    return;
  }
  console.info(entry);
}

function getSentry(): SentryLike | undefined {
  if (typeof window === "undefined") return undefined;
  return window.Sentry;
}

export function initClientTelemetry() {
  if (typeof window === "undefined") return;
  if (sentryInitialized) return;
  if (!sentryDsn) return;

  const sentry = getSentry();
  if (!sentry?.init) return;

  sentry.init({
    dsn: sentryDsn,
    environment: sentryEnvironment,
  });
  sentryInitialized = true;
}

export function captureFrontendCrash(
  error: unknown,
  context: Record<string, unknown> = {},
) {
  const message = toErrorMessage(error);
  emit("error", "FrontendCrash", {
    message,
    ...context,
  });

  initClientTelemetry();
  const sentry = getSentry();
  if (!sentry) return;

  if (sentry.withScope && sentry.captureException) {
    sentry.withScope((scope) => {
      scope.setTag?.("event", "frontend_crash");
      scope.setLevel?.("error");
      scope.setContext?.("context", context);
      sentry.captureException?.(error instanceof Error ? error : new Error(message));
    });
    return;
  }

  sentry.captureException?.(error instanceof Error ? error : new Error(message));
}

export function logApiFailure(payload: ApiFailurePayload) {
  const {
    level = "error",
    expected = false,
    endpoint,
    method,
    status,
    traceId,
    message,
  } = payload;

  emit(level, "ApiRequestFailed", {
    endpoint,
    method,
    status,
    traceId,
    message,
    expected,
  });

  // Expected failures (e.g., stale local session hint -> /api/Me 401)
  // should not create Sentry noise.
  if (expected) return;
  if (level !== "error" && (status ?? 0) < 500) return;

  initClientTelemetry();
  const sentry = getSentry();
  if (!sentry) return;

  const text = `API ${method ?? "GET"} ${endpoint} failed`;
  if (sentry.withScope && sentry.captureMessage) {
    sentry.withScope((scope) => {
      scope.setTag?.("event", "api_failure");
      if (traceId) scope.setTag?.("traceId", traceId);
      if (typeof status === "number") {
        scope.setTag?.("status", String(status));
      }
      scope.setContext?.("api", {
        endpoint,
        method: method ?? "",
        status: status ?? null,
        traceId: traceId ?? null,
        message: message ?? null,
      });
      sentry.captureMessage?.(text);
    });
    return;
  }

  sentry.captureMessage?.(text);
}

export function logUiFailure(payload: UiFailurePayload) {
  emit("warn", payload.event, {
    reason: payload.reason,
    ...(payload.details ?? {}),
  });

  initClientTelemetry();
  const sentry = getSentry();
  if (!sentry?.captureMessage) return;

  if (sentry.withScope) {
    sentry.withScope((scope) => {
      scope.setTag?.("event", "ui_failure");
      scope.setTag?.("uiEvent", payload.event);
      scope.setContext?.("ui", {
        reason: payload.reason,
        ...(payload.details ?? {}),
      });
      sentry.captureMessage?.(`${payload.event}: ${payload.reason}`);
    });
    return;
  }

  sentry.captureMessage(`${payload.event}: ${payload.reason}`);
}
