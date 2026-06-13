"use client";

import { useEffect } from "react";
import { captureFrontendCrash } from "@/app/lib/telemetry";

export default function GlobalError({
  error,
  reset,
}: {
  error: Error & { digest?: string };
  reset: () => void;
}) {
  useEffect(() => {
    captureFrontendCrash(error, {
      source: "global-error-boundary",
      digest: error.digest ?? null,
    });
  }, [error]);

  return (
    <html lang="en">
      <body className="p-6">
        <div className="mx-auto max-w-xl rounded-xl border bg-background p-6">
          <h2 className="text-lg font-semibold">Something went wrong</h2>
          <p className="mt-2 text-sm text-muted-foreground">
            The issue has been recorded. Please try again.
          </p>
          <button
            type="button"
            onClick={reset}
            className="mt-4 rounded-md border px-3 py-2 text-sm"
          >
            Try again
          </button>
        </div>
      </body>
    </html>
  );
}

