import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("@/app/lib/poiImagesApi", () => ({
  getPoiImages: vi.fn(),
}));

import PoiImageModal from "@/app/components/PoiImageModal";
import { getPoiImages } from "@/app/lib/poiImagesApi";
import { samplePoiImagesResponse } from "@/tests/support/tripFixtures";
import { toast } from "sonner";

describe("PoiImageModal", () => {
  beforeEach(() => {
    vi.mocked(getPoiImages).mockReset();
    vi.mocked(toast.error).mockReset();
  });

  it("loads images, responds to arrow keys, and closes on escape", async () => {
    const user = userEvent.setup();
    const onClose = vi.fn();
    vi.mocked(getPoiImages).mockResolvedValue(samplePoiImagesResponse);

    render(
      <PoiImageModal
        destination="Wellington"
        name="Cable Car Lookout"
        canonicalName="Wellington Cable Car"
        placeType="viewpoint"
        category="landmark"
        isOpen
        onClose={onClose}
      />,
    );

    expect(await screen.findByAltText("Cable Car Lookout preview 1")).toBeVisible();

    await user.keyboard("{ArrowRight}");

    expect(await screen.findByAltText("Cable Car Lookout preview 2")).toBeVisible();

    await user.keyboard("{Escape}");

    expect(onClose).toHaveBeenCalledTimes(1);
  });

  it("shows an inline error when image loading fails", async () => {
    vi.mocked(getPoiImages).mockRejectedValue(new Error("Image provider unavailable"));

    render(
      <PoiImageModal
        destination="Wellington"
        name="Museum Morning"
        canonicalName="Museum of New Zealand Te Papa Tongarewa"
        placeType="museum"
        category="other"
        isOpen
        onClose={() => undefined}
      />,
    );

    expect(await screen.findByText("Image provider unavailable")).toBeVisible();
    expect(toast.error).toHaveBeenCalledWith("POI image load failed", {
      description: "Image provider unavailable",
    });
  });
});
