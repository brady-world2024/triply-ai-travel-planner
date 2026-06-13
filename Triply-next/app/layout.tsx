// app/layout.tsx
import "./globals.css";
import Script from "next/script";
import { Toaster } from "@/components/ui/sonner";
import TelemetryBootstrap from "@/app/components/TelemetryBootstrap";

export default function RootLayout({ children }: { children: React.ReactNode }) {
  const hasSentryDsn = !!process.env.NEXT_PUBLIC_SENTRY_DSN?.trim();

  return (
    <html lang="en">
      <body>
        {hasSentryDsn ? (
          <Script
            src="https://browser.sentry-cdn.com/7.120.4/bundle.min.js"
            strategy="afterInteractive"
            crossOrigin="anonymous"
          />
        ) : null}
        <TelemetryBootstrap />
        <main className="min-h-screen">{children}</main>
        <Toaster richColors />
      </body>
    </html>
  );
}
