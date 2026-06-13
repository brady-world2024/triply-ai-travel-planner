"use client";

import { useEffect } from "react";
import { captureFrontendCrash, initClientTelemetry } from "@/app/lib/telemetry";

export default function TelemetryBootstrap() {
  useEffect(() => {
    initClientTelemetry();
    const initRetry = window.setInterval(() => {
      initClientTelemetry();
    }, 2000);
    const initRetryStop = window.setTimeout(() => {
      window.clearInterval(initRetry);
    }, 30000);

    const onError = (event: ErrorEvent) => {
      captureFrontendCrash(event.error ?? new Error(event.message), {
        source: "window.error",
        filename: event.filename,
        lineno: event.lineno,
        colno: event.colno,
      });
    };

    const onUnhandledRejection = (event: PromiseRejectionEvent) => {
      captureFrontendCrash(event.reason, {
        source: "window.unhandledrejection",
      });
    };

    window.addEventListener("error", onError);
    window.addEventListener("unhandledrejection", onUnhandledRejection);

    return () => {
      window.clearTimeout(initRetryStop);
      window.clearInterval(initRetry);
      window.removeEventListener("error", onError);
      window.removeEventListener("unhandledrejection", onUnhandledRejection);
    };
  }, []);

  return null;
}
