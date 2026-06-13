import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";

const push = vi.fn();

vi.mock("next/navigation", () => ({
  useRouter: () => ({
    push,
  }),
}));

vi.mock("@/app/lib/api", () => ({
  postTrip: vi.fn(),
}));

import TripForm from "@/app/components/TripForm";
import { postTrip } from "@/app/lib/api";
import { SAMPLE_SHARE_URL, SAMPLE_TRIP_ID } from "@/tests/support/tripFixtures";
import { toast } from "sonner";

function addDays(days: number): string {
  const date = new Date();
  date.setDate(date.getDate() + days);
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, "0");
  const day = String(date.getDate()).padStart(2, "0");
  return `${year}-${month}-${day}`;
}

function fillValidDates() {
  fireEvent.change(screen.getByLabelText("Depart"), {
    target: { value: addDays(5) },
  });
  fireEvent.change(screen.getByLabelText("Return"), {
    target: { value: addDays(8) },
  });
}

describe("TripForm", () => {
  beforeEach(() => {
    push.mockReset();
    vi.mocked(postTrip).mockReset();
    vi.mocked(toast.success).mockReset();
    vi.mocked(toast.error).mockReset();
    window.sessionStorage.clear();
  });

  it("shows local validation before submitting empty forms", async () => {
    const user = userEvent.setup();

    render(<TripForm />);

    await user.click(screen.getByRole("button", { name: "Create itinerary" }));

    expect(await screen.findByText("Destination required")).toBeVisible();
    expect(screen.getByText("Depart date required")).toBeVisible();
    expect(screen.getByText("Return date required")).toBeVisible();
    expect(postTrip).not.toHaveBeenCalled();
  });

  it("prefills the destination and routes to the created trip after success", async () => {
    const user = userEvent.setup();
    vi.mocked(postTrip).mockResolvedValue({
      tripId: SAMPLE_TRIP_ID,
      shareUrl: SAMPLE_SHARE_URL,
    } as Awaited<ReturnType<typeof postTrip>>);

    render(
      <TripForm
        prefillRequest={{
          destination: "Tokyo",
          requestId: 1,
        }}
      />,
    );

    await waitFor(() => {
      expect(screen.getByLabelText("Destination")).toHaveValue("Tokyo");
    });
    fillValidDates();

    await user.click(screen.getByRole("button", { name: "Create itinerary" }));

    await waitFor(() => {
      expect(postTrip).toHaveBeenCalledWith(
        expect.objectContaining({
          destination: "Tokyo",
          departTime: addDays(5),
          returnTime: addDays(8),
          preference: "CompactTravel",
          theme: "LeisureTravel",
          localTravel: "SelfDriving",
        }),
      );
    });

    expect(toast.success).toHaveBeenCalledWith("Trip created");
    expect(push).toHaveBeenCalledWith(`/trip/${SAMPLE_TRIP_ID}`);
  });

  it("renders the throttled state when trip creation is rate-limited", async () => {
    const user = userEvent.setup();
    vi.mocked(postTrip).mockRejectedValue({
      status: 429,
      message:
        "You have reached the trip creation limit. Please wait a moment before creating another trip.",
      retryAfterSeconds: 65,
      data: {
        retryAfterSeconds: 65,
      },
    });

    render(<TripForm />);

    await user.type(screen.getByLabelText("Destination"), "Seoul");
    fillValidDates();
    await user.click(screen.getByRole("button", { name: "Create itinerary" }));

    expect(
      await screen.findByText("You have reached the trip creation limit."),
    ).toBeVisible();
    expect(await screen.findByText(/^Try again in \d{2}:\d{2}$/)).toBeVisible();
    await waitFor(() => {
      expect(screen.getByRole("button", { name: "Create itinerary" })).toBeDisabled();
    });
    expect(window.sessionStorage.getItem("triply_trip_creation_rate_limit_until")).not.toBeNull();
    expect(toast.error).toHaveBeenCalledWith(
      "Trip creation limit reached",
      expect.objectContaining({
        description: expect.stringContaining("01:05"),
      }),
    );
  });
});
