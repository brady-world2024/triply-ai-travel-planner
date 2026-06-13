"use client";

import { toast } from "sonner";
import { Copy, Mail, Printer, Share2 } from "lucide-react";

import { Button } from "@/components/ui/button";
import { logUiFailure } from "@/app/lib/telemetry";
import { cn } from "@/lib/utils";

export default function ShareBar({
  shareUrl,
  title,
  embedded = false,
  className,
}: {
  shareUrl: string;
  title: string;
  embedded?: boolean;
  className?: string;
}) {
  const details = { channel: "share", page: typeof window !== "undefined" ? window.location.pathname : "" };
  const trimmedUrl = shareUrl.replace(/^https?:\/\//, "");

  const onCopy = async () => {
    try {
      await navigator.clipboard.writeText(shareUrl);
      toast.success("Link copied");
    } catch (err: unknown) {
      logUiFailure({
        event: "ShareCopyFailed",
        reason: err instanceof Error ? err.message : "clipboard_write_failed",
        details,
      });
      toast.error("Failed to copy");
    }
  };

  const onEmail = () => {
    try {
      const subject = encodeURIComponent(`Trip plan: ${title}`);
      const body = encodeURIComponent(`Here is the trip plan link:\n\n${shareUrl}\n`);
      window.location.href = `mailto:?subject=${subject}&body=${body}`;
    } catch (err: unknown) {
      logUiFailure({
        event: "ShareEmailFailed",
        reason: err instanceof Error ? err.message : "mailto_navigation_failed",
        details,
      });
      toast.error("Failed to open email app");
    }
  };

  const onWhatsApp = () => {
    try {
      const text = encodeURIComponent(`Trip plan: ${title}\n${shareUrl}`);
      const opened = window.open(`https://wa.me/?text=${text}`, "_blank");
      if (!opened) {
        logUiFailure({
          event: "ShareWhatsAppFailed",
          reason: "popup_blocked_or_window_open_failed",
          details,
        });
        toast.error("Failed to open WhatsApp share");
      }
    } catch (err: unknown) {
      logUiFailure({
        event: "ShareWhatsAppFailed",
        reason: err instanceof Error ? err.message : "whatsapp_navigation_failed",
        details,
      });
      toast.error("Failed to open WhatsApp share");
    }
  };

  const onPrint = () => {
    try {
      window.print();
    } catch (err: unknown) {
      logUiFailure({
        event: "TripExportFailed",
        reason: err instanceof Error ? err.message : "window_print_failed",
        details: { ...details, exportType: "printPdf" },
      });
      toast.error("Failed to start print/export");
    }
  };

  return (
    <div
      className={cn(
        "no-print space-y-4",
        embedded ? "" : "triply-panel px-5 py-5 sm:px-6",
        className,
      )}
    >
      <div className="space-y-2">
        <p className="triply-kicker">Share this itinerary</p>
        <h3 className="text-lg font-semibold text-foreground">Send a polished public trip page</h3>
        <p className="text-sm leading-6 text-muted-foreground">
          Copy the link, send it directly, or export the trip as a clean print-ready page.
        </p>
      </div>

      <div
        className="rounded-[22px] border border-border/70 bg-white/75 px-4 py-3 text-sm leading-6 text-muted-foreground shadow-[0_12px_28px_rgba(35,33,28,0.05)]"
        data-testid="share-url"
      >
        {trimmedUrl}
      </div>

      <div className="grid gap-2 sm:grid-cols-2">
        <Button variant="secondary" className="w-full justify-start" onClick={onPrint}>
          <Printer className="h-4 w-4" />
          Export A4 (Print/PDF)
        </Button>

        <Button variant="outline" className="w-full justify-start" onClick={onCopy}>
          <Copy className="h-4 w-4" />
          Copy link
        </Button>

        <Button variant="outline" className="w-full justify-start" onClick={onEmail}>
          <Mail className="h-4 w-4" />
          Email
        </Button>

        <Button variant="outline" className="w-full justify-start" onClick={onWhatsApp}>
          <Share2 className="h-4 w-4" />
          WhatsApp
        </Button>
      </div>
    </div>
  );
}
