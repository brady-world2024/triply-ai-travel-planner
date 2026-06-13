import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("@/app/lib/telemetry", () => ({
  logUiFailure: vi.fn(),
}));

import ShareBar from "@/app/components/ShareBar";
import { logUiFailure } from "@/app/lib/telemetry";
import { toast } from "sonner";

describe("ShareBar", () => {
  let writeTextSpy: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    vi.mocked(logUiFailure).mockReset();
    vi.mocked(toast.success).mockReset();
    vi.mocked(toast.error).mockReset();
    writeTextSpy = vi.fn().mockResolvedValue(undefined);

    Object.defineProperty(navigator, "clipboard", {
      configurable: true,
      value: {
        writeText: writeTextSpy,
      },
    });
  });

  it("copies the share URL to the clipboard", async () => {
    render(
      <ShareBar
        shareUrl="https://triply.example/share/mock"
        title="Wellington Weekend"
      />,
    );

    fireEvent.click(screen.getByRole("button", { name: "Copy link" }));

    await waitFor(() => {
      expect(writeTextSpy).toHaveBeenCalledWith("https://triply.example/share/mock");
    });
    expect(toast.success).toHaveBeenCalledWith("Link copied");
  });

  it("starts the browser print flow", async () => {
    const user = userEvent.setup();
    const printSpy = vi.spyOn(window, "print").mockImplementation(() => undefined);

    render(
      <ShareBar
        shareUrl="https://triply.example/share/mock"
        title="Wellington Weekend"
      />,
    );

    await user.click(screen.getByRole("button", { name: "Export A4 (Print/PDF)" }));

    expect(printSpy).toHaveBeenCalledTimes(1);
  });

  it("logs and surfaces WhatsApp pop-up failures", async () => {
    const user = userEvent.setup();
    const openSpy = vi.spyOn(window, "open").mockReturnValue(null);

    render(
      <ShareBar
        shareUrl="https://triply.example/share/mock"
        title="Wellington Weekend"
      />,
    );

    await user.click(screen.getByRole("button", { name: "WhatsApp" }));

    expect(openSpy).toHaveBeenCalledTimes(1);
    expect(logUiFailure).toHaveBeenCalledWith(
      expect.objectContaining({
        event: "ShareWhatsAppFailed",
      }),
    );
    expect(toast.error).toHaveBeenCalledWith("Failed to open WhatsApp share");
  });
});
